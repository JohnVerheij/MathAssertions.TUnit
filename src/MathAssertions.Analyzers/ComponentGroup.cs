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

    /// <summary>Finds the groups of a block, in source order.</summary>
    /// <param name="block">The block.</param>
    /// <param name="model">The semantic model of its tree.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <param name="cancellationToken">The analysis token.</param>
    /// <returns>The groups.</returns>
    public static IEnumerable<ComponentGroup> Find(SyntaxNode block, SemanticModel model, MathSymbols symbols, CancellationToken cancellationToken)
    {
        var run = new List<ComponentAssertion>();
        foreach (var statement in block.ChildNodes().OfType<StatementSyntax>())
        {
            var assertion = ComponentAssertion.Parse(statement, model, symbols, cancellationToken);
            if (run.Count > 0 && (assertion is null || !Continues(run, assertion)))
            {
                if (Close(run, model, symbols) is { } group)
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

        if (Close(run, model, symbols) is { } last)
        {
            yield return last;
        }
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
    /// <returns>The group, or <see langword="null"/> when the run is a single statement, runs in an <c>Assert.Multiple</c>
    /// scope (where each assertion reports its own failure, a form the README offers for a separate check per axis),
    /// asserts only some components (no single assertion says "only X and Y"), or is out of component order with an
    /// expected value that the fix could not move.</returns>
    private static ComponentGroup? Close(List<ComponentAssertion> run, SemanticModel model, MathSymbols symbols)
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
        return string.Equals(string.Concat(asserted), components, StringComparison.Ordinal) && MayReorder(run, asserted)
            ? new ComponentGroup([.. run], asserted, numericsType)
            : null;
    }

    /// <summary>Whether the fix may write the expected values in component order: the statements are in that order
    /// already, or every expected value is a constant or free of side effects, so that evaluating them in another order
    /// changes nothing.</summary>
    /// <param name="run">The run, in the order of the statements.</param>
    /// <param name="ordered">Its components in component order.</param>
    /// <returns>Whether it may.</returns>
    private static bool MayReorder(List<ComponentAssertion> run, string[] ordered)
        => run.Select(static assertion => assertion.Component).SequenceEqual(ordered, StringComparer.Ordinal)
            || run.TrueForAll(static assertion => assertion.ExpectedIsStable);

    /// <summary>Whether an operation runs in a scope of TUnit's <c>Assert.Multiple</c>: in the body of a
    /// <see langword="using"/> statement on one, or after a <see langword="using"/> declaration of one in its block or an
    /// enclosing block.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>Whether it does.</returns>
    private static bool InAssertMultiple(IOperation operation, MathSymbols symbols)
    {
        for (var node = operation; node.Parent is { } parent; node = parent)
        {
            var child = node;
            IEnumerable<IOperation> scopes = parent switch
            {
                IUsingOperation usingStatement => [usingStatement.Resources],
                IBlockOperation block => block.Operations.TakeWhile(statement => !ReferenceEquals(statement, child)).OfType<IUsingDeclarationOperation>(),
                _ => [],
            };
            if (scopes.SelectMany(static scope => scope.DescendantsAndSelf())
                .OfType<IInvocationOperation>()
                .Any(invocation => symbols.IsAssertMultiple(invocation.TargetMethod)))
            {
                return true;
            }
        }

        return false;
    }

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
}
