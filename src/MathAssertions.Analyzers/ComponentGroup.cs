using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace MathAssertions.Analyzers;

/// <summary>
/// Consecutive component assertions in one block that together assert every component of one value, on the same
/// receiver and with the same tolerance: what <c>MATHA001</c> reports and its code fix replaces with one assertion.
/// </summary>
internal sealed class ComponentGroup
{
    /// <summary>Initializes a new instance of the <see cref="ComponentGroup"/> class.</summary>
    /// <param name="assertions">The assertions, in the order of the statements.</param>
    /// <param name="components">The components of the receiver's type, in the order of the single-assertion form.</param>
    /// <param name="numericsType">The <c>System.Numerics</c> type of the receiver, or <see langword="null"/> for a type
    /// whose components are <see langword="double"/>, which is asserted as a tuple.</param>
    private ComponentGroup(IReadOnlyList<ComponentAssertion> assertions, IReadOnlyList<string> components, ITypeSymbol? numericsType)
    {
        Assertions = assertions;
        Components = components;
        NumericsType = numericsType;
    }

    /// <summary>Gets the assertions, in the order of the statements.</summary>
    public IReadOnlyList<ComponentAssertion> Assertions { get; }

    /// <summary>Gets the components of the receiver's type, in the order of the single-assertion form.</summary>
    public IReadOnlyList<string> Components { get; }

    /// <summary>Gets the <c>System.Numerics</c> type of the receiver, or <see langword="null"/> for the tuple form.</summary>
    public ITypeSymbol? NumericsType { get; }

    /// <summary>Gets the first assertion, where the diagnostic is reported.</summary>
    public ComponentAssertion First => Assertions[0];

    /// <summary>Finds the groups of a block, in source order. A block with fewer than two statements that can be component
    /// assertions by their syntax (<see cref="ComponentAssertion.IsCandidate"/>) has none, and is skipped without an
    /// allocation or any semantic analysis.</summary>
    /// <param name="block">The block.</param>
    /// <param name="model">The semantic model of its tree.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <param name="cancellationToken">The analysis token.</param>
    /// <returns>The groups.</returns>
    public static IEnumerable<ComponentGroup> Find(SyntaxNode block, SemanticModel model, MathSymbols symbols, CancellationToken cancellationToken)
        => HasTwoCandidates(block) ? FindInBlock(block, model, symbols, cancellationToken) : [];

    /// <summary>Finds the groups of a block, in source order.</summary>
    /// <param name="block">The block.</param>
    /// <param name="model">The semantic model of its tree.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <param name="cancellationToken">The analysis token.</param>
    /// <returns>The groups.</returns>
    private static IEnumerable<ComponentGroup> FindInBlock(SyntaxNode block, SemanticModel model, MathSymbols symbols, CancellationToken cancellationToken)
    {
        var run = new List<ComponentAssertion>();
        foreach (var statement in block.ChildNodes().OfType<StatementSyntax>())
        {
            var assertion = ComponentAssertion.Parse(statement, model, symbols, cancellationToken);
            if (run.Count > 0 && (assertion is null || !Continues(run, assertion)))
            {
                if (Close(run, model, symbols, cancellationToken) is { } group)
                {
                    yield return group;
                }

                run = [];
            }

            if (assertion is not null)
            {
                run.Add(assertion);
            }
        }

        if (Close(run, model, symbols, cancellationToken) is { } last)
        {
            yield return last;
        }
    }

    /// <summary>Whether a block has at least two statements that can be component assertions by their syntax, looked at
    /// through the block's list of children, a value type, so without an allocation.</summary>
    /// <param name="block">The block.</param>
    /// <returns>Whether it has.</returns>
    private static bool HasTwoCandidates(SyntaxNode block)
    {
        var children = block.ChildNodesAndTokens();
        var candidates = 0;
        for (var index = 0; index < children.Count && candidates < 2; index++)
        {
            if (ComponentAssertion.IsCandidate(children[index].AsNode()))
            {
                candidates++;
            }
        }

        return candidates is 2;
    }

    /// <summary>Finds the group whose first statement is at <paramref name="span"/>, for the code fix.</summary>
    /// <param name="root">The root of the tree.</param>
    /// <param name="model">The semantic model of the tree.</param>
    /// <param name="span">The span of the diagnostic: the first statement of the group.</param>
    /// <param name="cancellationToken">The token.</param>
    /// <returns>The group, or <see langword="null"/> when the code no longer has one there.</returns>
    public static ComponentGroup? FindAt(SyntaxNode root, SemanticModel model, TextSpan span, CancellationToken cancellationToken)
    {
        if (root.FindNode(span).Parent is not BlockSyntax block)
        {
            return null;
        }

        return Find(block, model, MathSymbols.Create(model.Compilation), cancellationToken)
            .FirstOrDefault(group => group.First.Statement.Span == span);
    }

    /// <summary>Renders the single assertion that replaces the group.</summary>
    /// <param name="forMessage">Whether the text is for the diagnostic's message: the expected values then read
    /// <c>...</c>, a <c>System.Numerics</c> type its plain name, and the tolerance is on one line. Otherwise the text is the
    /// code of the fix, with the expected values and the tolerance as written and the type's fully qualified name.</param>
    /// <returns>The assertion, without <see langword="await"/> and the semicolon.</returns>
    public string Render(bool forMessage)
    {
        var receiver = First.ReceiverText;
        var expected = forMessage
            ? "..."
            : string.Join(", ", Components.Select(component => Assertion(component).Expected.ToString()));
        string value;
        if (NumericsType is null)
        {
            value = "(" + string.Join(", ", Components.Select(component => receiver + "." + component)) + ")";
            expected = "(" + expected + ")";
        }
        else
        {
            value = receiver;
            var type = forMessage ? NumericsType.Name : NumericsType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            expected = "new " + type + "(" + expected + ")";
        }

        // The message is one line; the fix writes the tolerance as written.
        var tolerance = forMessage ? ComponentAssertion.OneLine(First.Tolerance) : First.Tolerance.ToString();
        return First.That + "(" + value + ").IsApproximatelyEqualTo(" + expected + ", " + tolerance + ")";
    }

    /// <summary>Whether <paramref name="next"/> continues the run: same receiver and tolerance, a component the run does not
    /// have yet, and nothing but white space between it and the run's last statement (the fix would drop a comment or a
    /// directive there).</summary>
    /// <param name="run">The run so far.</param>
    /// <param name="next">The assertion of the next statement.</param>
    /// <returns>Whether it continues the run.</returns>
    private static bool Continues(List<ComponentAssertion> run, ComponentAssertion next)
        => SyntaxFactory.AreEquivalent(run[0].Receiver, next.Receiver)
            && SyntaxFactory.AreEquivalent(run[0].Tolerance, next.Tolerance)
            && !run.Exists(assertion => string.Equals(assertion.Component, next.Component, StringComparison.Ordinal))
            && ComponentAssertion.IsBlank(run[run.Count - 1].Statement.GetTrailingTrivia())
            && ComponentAssertion.IsBlank(next.Statement.GetLeadingTrivia());

    /// <summary>Makes a group of a run that asserts every component of its receiver's type.</summary>
    /// <param name="run">The run.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <param name="cancellationToken">The analysis token.</param>
    /// <returns>The group, or <see langword="null"/> when the run is a single statement, may run in an
    /// <c>Assert.Multiple</c> scope (where each assertion reports its own failure, a form the README offers for a separate
    /// check per axis; see <see cref="InAssertMultiple"/>),
    /// asserts only some components (no single assertion says "only X and Y"), has an expected value that one assertion
    /// would evaluate with another outcome (see <see cref="DoesWhatTheStatementsDo"/>), or would call another
    /// <c>That</c> than TUnit's or another <c>IsApproximatelyEqualTo</c> than this package's (see
    /// <see cref="CallsTUnitAndThePackage"/>).</returns>
    private static ComponentGroup? Close(List<ComponentAssertion> run, SemanticModel model, MathSymbols symbols, CancellationToken cancellationToken)
    {
        if (run.Count < 2 || InAssertMultiple(run[0].Operation, symbols))
        {
            return null;
        }

        var type = run[0].ReceiverType;
        var numerics = symbols.NumericsComponents(type);
        var numericsType = numerics is null ? null : type;
        var components = numerics ?? DoubleComponents(type, model, run[0].Statement.SpanStart);
        string[] asserted = [.. ComponentAssertion.Order.Where(
            component => run.Exists(assertion => string.Equals(assertion.Component, component, StringComparison.Ordinal)))];
        if (!string.Equals(string.Concat(asserted), components, StringComparison.Ordinal) || !DoesWhatTheStatementsDo(run, new ValueEvaluator(model, symbols, run[0].Statement.SpanStart, cancellationToken)))
        {
            return null;
        }

        var group = new ComponentGroup([.. run], asserted, numericsType);
        return group.CallsTUnitAndThePackage(model, symbols) ? group : null;
    }

    /// <summary>
    /// Whether one assertion does what the statements do with their expected values. Each statement reads its component,
    /// evaluates its expected value and the tolerance (in the order the arguments are written), and then checks the
    /// component, so it evaluates its expected value only when every statement before it passed. The single assertion
    /// reads the value, evaluates every expected value in component order and then the tolerance, once, and only then
    /// checks the components. So every expected value must be free of side effects, as the fix evaluates it in another
    /// order and after every read of the value; and every expected value but the first statement's must not throw, as the
    /// fix evaluates it before the checks of the statements before it, whose failure its exception would replace: a
    /// <see langword="catch"/> around the statements could then turn a failing test into a passing one. The first
    /// statement evaluates its expected value and the tolerance before any check, as the single assertion does, so either
    /// may throw, but not both when the statement evaluates the tolerance first: the single assertion would throw the
    /// expected value's exception instead of the tolerance's.
    /// <para>What can throw is judged by what nullable analysis knows before the statements: a dereference in a statement
    /// teaches it that a value is not <see langword="null"/> after that statement, but the single assertion may evaluate
    /// a later statement's expected value before that dereference.</para>
    /// </summary>
    /// <param name="run">The run, in the order of the statements.</param>
    /// <param name="knownBefore">The evaluator that asks nullable analysis what it knows before the first statement.</param>
    /// <returns>Whether it does.</returns>
    private static bool DoesWhatTheStatementsDo(List<ComponentAssertion> run, ValueEvaluator knownBefore)
    {
        var first = run[0];
        var firstExpected = knownBefore.Evaluate(first.ExpectedOperation);
        return firstExpected is not Evaluation.HasSideEffects
            && (firstExpected is Evaluation.CannotThrow
                || !first.EvaluatesToleranceFirst
                || knownBefore.Evaluate(first.ToleranceOperation) is Evaluation.CannotThrow)
            && run.Skip(1).All(assertion => knownBefore.Evaluate(assertion.ExpectedOperation) is Evaluation.CannotThrow);
    }

    /// <summary>Whether an operation may run in a scope of TUnit's <c>Assert.Multiple</c>: in the body of a
    /// <see langword="using"/> statement, or after a <see langword="using"/> declaration in its block or an enclosing
    /// block, whose resource may be one (see <see cref="MayBeAScope"/>).</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>Whether it may.</returns>
    private static bool InAssertMultiple(IOperation operation, MathSymbols symbols)
    {
        for (var node = operation; node.Parent is { } parent; node = parent)
        {
            var child = node;
            IEnumerable<IOperation> resources = parent switch
            {
                IUsingOperation usingStatement => [usingStatement.Resources],
                IBlockOperation block => block.Operations.TakeWhile(statement => !ReferenceEquals(statement, child))
                    .OfType<IUsingDeclarationOperation>()
                    .Select(static declaration => declaration.DeclarationGroup),
                _ => [],
            };
            if (resources.Any(resource => MayBeAScope(resource, symbols)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the resource of a <see langword="using"/> statement or declaration may be a scope of
    /// <c>Assert.Multiple</c>: it has the type <c>Assert.Multiple</c> returns (an expression of that type as written, a
    /// cast to it included, or a variable declared with it), as a scope held in a variable or returned by a helper does,
    /// or it calls <c>Assert.Multiple</c>.
    /// That type is <c>System.IDisposable</c>, so any resource of that type counts: the analyzer cannot tell the scope
    /// from another one, and a group left alone costs less than a group reported where each assertion should report its
    /// own failure.</summary>
    /// <param name="resource">The resource: an expression, or the declaration of the variables.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>Whether it may.</returns>
    private static bool MayBeAScope(IOperation resource, MathSymbols symbols)
        => (resource is IVariableDeclarationGroupOperation group
                ? group.Declarations.SelectMany(static declaration => declaration.Declarators)
                    .Any(declarator => MathSymbols.Is(declarator.Symbol.Type, symbols.MultipleScope))
                : MathSymbols.Is(resource.Type, symbols.MultipleScope))
            || resource.DescendantsAndSelf().OfType<IInvocationOperation>().Any(invocation => symbols.IsAssertMultiple(invocation.TargetMethod));

    /// <summary>Gets the components of a type that has <see langword="double"/> <c>X</c>, <c>Y</c> and <c>Z</c>, and no
    /// <c>W</c> or a <see langword="double"/> one: the types of the tuple form. A component is an instance field or
    /// property that the code at <paramref name="position"/> can read.</summary>
    /// <param name="type">The type.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="position">The position of the code that reads the components.</param>
    /// <returns><c>XYZ</c>, <c>XYZW</c>, or <see langword="null"/> for any other type.</returns>
    private static string? DoubleComponents(ITypeSymbol? type, SemanticModel model, int position)
    {
        var found = new List<string>();
        foreach (var name in ComponentAssertion.Order)
        {
            var types = model.LookupSymbols(position, type, name).Select(ValueType).OfType<ITypeSymbol>().ToList();
            if (types.Count is 0)
            {
                break;
            }

            if (!types.TrueForAll(static memberType => memberType.SpecialType is SpecialType.System_Double))
            {
                return null;
            }

            found.Add(name);
        }

        var components = string.Concat(found);
        return string.Equals(components, "XYZ", StringComparison.Ordinal) || string.Equals(components, "XYZW", StringComparison.Ordinal)
            ? components
            : null;
    }

    /// <summary>Gets the type of an instance field or property.</summary>
    /// <param name="member">A member.</param>
    /// <returns>Its type, or <see langword="null"/> for another member.</returns>
    private static ITypeSymbol? ValueType(ISymbol member) => member switch
    {
        IFieldSymbol { IsStatic: false } field => field.Type,
        IPropertySymbol { IsStatic: false } property => property.Type,
        _ => null,
    };

    /// <summary>Gets the assertion of a component.</summary>
    /// <param name="component">The component.</param>
    /// <returns>The assertion.</returns>
    private ComponentAssertion Assertion(string component)
        => Assertions.First(assertion => string.Equals(assertion.Component, component, StringComparison.Ordinal));

    /// <summary>Whether the single assertion, bound where the group's first statement is, calls TUnit's <c>Assert.That</c>
    /// and an <c>IsApproximatelyEqualTo</c> of MathAssertions.TUnit. An applicable <c>IsApproximatelyEqualTo</c> that the
    /// code declares in an enclosing namespace comes first in C#'s lookup and would be called instead, checking something
    /// else or nothing; so would a <c>That</c> for the value's type from another class under <c>using static</c>, which the
    /// statements do not call for a component; and a project without MathAssertions.TUnit has no
    /// <c>IsApproximatelyEqualTo</c> to call.</summary>
    /// <param name="model">The semantic model.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>Whether it does.</returns>
    private bool CallsTUnitAndThePackage(SemanticModel model, MathSymbols symbols)
    {
        // The first member access is the called IsApproximatelyEqualTo, on the call of That.
        var assertion = SyntaxFactory.ParseExpression(Render(forMessage: false));
        var that = assertion.DescendantNodes().OfType<MemberAccessExpressionSyntax>().First().Expression;
        return Method(assertion) is { } method
            && MathSymbols.Is(method.ContainingAssembly, symbols.Adapter)
            && Method(that) is { } called
            && symbols.IsAssertThat(called);

        IMethodSymbol? Method(ExpressionSyntax call)
            => model.GetSpeculativeSymbolInfo(First.Statement.SpanStart, call, SpeculativeBindingOption.BindAsExpression).Symbol as IMethodSymbol;
    }
}
