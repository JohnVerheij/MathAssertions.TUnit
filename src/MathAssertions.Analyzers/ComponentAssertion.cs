using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace MathAssertions.Analyzers;

/// <summary>
/// A statement that asserts one component of a value within a tolerance, in one of two forms:
/// <c>await Assert.That(R.C).IsEqualTo(e).Within(t);</c> (TUnit) or
/// <c>await Assert.That(R.C).IsApproximatelyEqualTo(e, t);</c> (MathAssertions' scalar overloads). <c>R</c> is free of side
/// effects (a local, a parameter, <see langword="this"/>, or a chain of fields and properties without arguments), <c>C</c>
/// is <c>X</c>, <c>Y</c>, <c>Z</c> or <c>W</c>, and <c>t</c> is a constant or free of side effects too, so that one
/// assertion on the whole value evaluates them once without changing what the test does. The statement has no syntax
/// error, no comment or directive inside it, and no argument besides <c>R.C</c>, <c>e</c> and <c>t</c> (such as a label
/// for <c>Assert.That</c>), so the fix drops nothing of it.
/// </summary>
internal sealed class ComponentAssertion
{
    /// <summary>The component names, in the order of the single-assertion form.</summary>
    internal static readonly string[] Order = ["X", "Y", "Z", "W"];

    /// <summary>Initializes a new instance of the <see cref="ComponentAssertion"/> class.</summary>
    /// <param name="statement">The statement.</param>
    /// <param name="operation">The awaited assertion.</param>
    /// <param name="that">The text that calls <c>Assert.That</c>.</param>
    /// <param name="receiver">The expression whose component is asserted.</param>
    /// <param name="receiverType">The type of <paramref name="receiver"/>.</param>
    /// <param name="component">The asserted component.</param>
    /// <param name="expected">The expected value of the component.</param>
    /// <param name="expectedIsStable">Whether the expected value is a constant or free of side effects.</param>
    /// <param name="tolerance">The tolerance.</param>
    private ComponentAssertion(
        StatementSyntax statement,
        IOperation operation,
        string that,
        ExpressionSyntax receiver,
        ITypeSymbol? receiverType,
        string component,
        SyntaxNode expected,
        bool expectedIsStable,
        SyntaxNode tolerance)
    {
        Statement = statement;
        Operation = operation;
        That = that;
        Receiver = receiver;
        ReceiverType = receiverType;
        Component = component;
        Expected = expected;
        ExpectedIsStable = expectedIsStable;
        Tolerance = tolerance;
    }

    /// <summary>Gets the statement.</summary>
    public StatementSyntax Statement { get; }

    /// <summary>Gets the awaited assertion, whose ancestors tell whether it runs in an <c>Assert.Multiple</c> scope.</summary>
    public IOperation Operation { get; }

    /// <summary>Gets the text that calls <c>Assert.That</c>: <c>Assert.That</c> as written before the type arguments, or
    /// <c>That</c> under a <c>using static</c>, without white space or line breaks.</summary>
    public string That { get; }

    /// <summary>Gets the expression whose component is asserted (<c>R</c>).</summary>
    public ExpressionSyntax Receiver { get; }

    /// <summary>Gets <see cref="Receiver"/> as text on one line, its white space normalized, as the message and the fix
    /// write it.</summary>
    public string ReceiverText => OneLine(Receiver);

    /// <summary>Gets the type of <see cref="Receiver"/>.</summary>
    public ITypeSymbol? ReceiverType { get; }

    /// <summary>Gets the asserted component: <c>X</c>, <c>Y</c>, <c>Z</c> or <c>W</c>.</summary>
    public string Component { get; }

    /// <summary>Gets the expression of the expected value of the component.</summary>
    public SyntaxNode Expected { get; }

    /// <summary>Gets a value indicating whether <see cref="Expected"/> is a constant or free of side effects, so that the
    /// fix may evaluate it in another order.</summary>
    public bool ExpectedIsStable { get; }

    /// <summary>Gets the expression of the tolerance.</summary>
    public SyntaxNode Tolerance { get; }

    /// <summary>Reads a statement as a component assertion.</summary>
    /// <param name="statement">The statement.</param>
    /// <param name="model">The semantic model of its tree.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <param name="cancellationToken">The analysis token.</param>
    /// <returns>The assertion, or <see langword="null"/> when the statement is not one.</returns>
    public static ComponentAssertion? Parse(StatementSyntax statement, SemanticModel model, MathSymbols symbols, CancellationToken cancellationToken)
    {
        if (Awaited(statement) is not { } awaited
            || model.GetOperation(awaited, cancellationToken) is not IInvocationOperation assertion
            || Shape(assertion, symbols) is not (var source, var expected, var tolerance)
            || ReadSource(source, symbols) is not (var that, var receiver, var access)
            || !IsStable(tolerance)
            // The fix would drop a comment or a directive inside the statement.
            || !IsBlank(Inside(statement)))
        {
            return null;
        }

        return new ComponentAssertion(
            statement,
            assertion,
            Callee(that.Syntax),
            access.Expression,
            receiver.Type,
            access.Name.Identifier.ValueText,
            expected.Syntax,
            IsStable(expected),
            tolerance.Syntax);
    }

    /// <summary>Whether trivia is only white space and line ends.</summary>
    /// <param name="trivia">The trivia.</param>
    /// <returns>Whether it holds no comment and no directive, which the fix would drop.</returns>
    public static bool IsBlank(IEnumerable<SyntaxTrivia> trivia)
        => trivia.All(static item => item.IsKind(SyntaxKind.WhitespaceTrivia) || item.IsKind(SyntaxKind.EndOfLineTrivia));

    /// <summary>Gathers the source, the expected value and the tolerance of an assertion form, when the call passes each of
    /// them.</summary>
    /// <param name="source">The source the assertion is called on, or <see langword="null"/>.</param>
    /// <param name="expected">The expected value, or <see langword="null"/>.</param>
    /// <param name="tolerance">The tolerance, or <see langword="null"/>.</param>
    /// <returns>The three values, or <see langword="null"/> when one of them is missing.</returns>
    internal static (IOperation Source, IOperation Expected, IOperation Tolerance)? Values(IOperation? source, IOperation? expected, IOperation? tolerance)
        => source is null || expected is null || tolerance is null ? null : (source, expected, tolerance);

    /// <summary>Gets the text of an expression on one line, its white space normalized.</summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The text.</returns>
    internal static string OneLine(SyntaxNode expression) => expression.NormalizeWhitespace().ToString();

    /// <summary>Gets the expression that a statement <c>await e;</c> awaits. A statement with a syntax error, such as code
    /// being typed, is left alone.</summary>
    /// <param name="statement">The statement.</param>
    /// <returns><c>e</c>, or <see langword="null"/> for another statement or one with a syntax error.</returns>
    private static ExpressionSyntax? Awaited(StatementSyntax statement)
        => statement is ExpressionStatementSyntax { Expression: AwaitExpressionSyntax awaited, ContainsDiagnostics: false }
            ? awaited.Expression
            : null;

    /// <summary>Reads the two assertion forms: TUnit's <c>IsEqualTo(e).Within(t)</c> and MathAssertions'
    /// <c>IsApproximatelyEqualTo(e, t)</c>, each with no other argument passed.</summary>
    /// <param name="assertion">The awaited invocation: <c>Within</c> or <c>IsApproximatelyEqualTo</c>.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>The source the assertion is called on (the result of <c>Assert.That</c> in a component assertion), the
    /// expected value and the tolerance; or <see langword="null"/> for another assertion.</returns>
    private static (IOperation Source, IOperation Expected, IOperation Tolerance)? Shape(IInvocationOperation assertion, MathSymbols symbols)
    {
        if (symbols.IsWithin(assertion.TargetMethod))
        {
            return assertion.Instance is IInvocationOperation isEqualTo
                && symbols.IsTUnitIsEqualTo(isEqualTo.TargetMethod)
                && MathSymbols.PassesAtMost(isEqualTo, 2)
                ? Values(MathSymbols.Argument(isEqualTo, 0), MathSymbols.Argument(isEqualTo, 1), MathSymbols.Argument(assertion, 0))
                : null;
        }

        return symbols.IsScalarApproximatelyEqualTo(assertion.TargetMethod) && MathSymbols.PassesAtMost(assertion, 3)
            ? Values(MathSymbols.Argument(assertion, 0), MathSymbols.Argument(assertion, 1), MathSymbols.Argument(assertion, 2))
            : null;
    }

    /// <summary>Reads the source of an assertion as <c>Assert.That(R.C)</c>: TUnit's <c>Assert.That</c> on a component
    /// <c>C</c> of a receiver <c>R</c> that is free of side effects, without a label passed for the expression.</summary>
    /// <param name="source">The source the assertion is called on.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>The <c>Assert.That</c> call, the receiver, and the member access <c>R.C</c>; or <see langword="null"/> for
    /// another source.</returns>
    private static (IInvocationOperation That, IOperation Receiver, MemberAccessExpressionSyntax Access)? ReadSource(IOperation source, MathSymbols symbols)
    {
        if (AssertThat(source, symbols) is not { } that
            || MathSymbols.Argument(that, 0) is not IMemberReferenceOperation { Instance: { } receiver, Syntax: MemberAccessExpressionSyntax access } component
            || !Order.Contains(component.Member.Name, StringComparer.Ordinal)
            || !IsSideEffectFree(receiver))
        {
            return null;
        }

        return (that, receiver, access);
    }

    /// <summary>Reads a source as TUnit's <c>Assert.That</c> on a value, with no label passed for the value's
    /// expression.</summary>
    /// <param name="source">The source the assertion is called on.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>The <c>Assert.That</c> call, or <see langword="null"/> for another source.</returns>
    private static IInvocationOperation? AssertThat(IOperation source, MathSymbols symbols)
        => MathSymbols.SkipConversions(source) is IInvocationOperation that
            && symbols.IsAssertThat(that.TargetMethod)
            && MathSymbols.PassesAtMost(that, 1)
            ? that
            : null;

    /// <summary>Whether a value is the same however often and in whatever order it is evaluated: a constant, or free of
    /// side effects. A conversion by a user-defined operator calls the operator, so it is neither.</summary>
    /// <param name="value">The tolerance or the expected value.</param>
    /// <returns>Whether it is stable.</returns>
    private static bool IsStable(IOperation value)
        => value.ConstantValue.HasValue || IsSideEffectFree(MathSymbols.SkipConversions(value));

    /// <summary>Whether evaluating an expression once instead of several times cannot change what a test does: a local, a
    /// parameter, <see langword="this"/>, or a field or a property without arguments of such an expression or of a
    /// type. The chain is walked in a loop, from the last member to its root.</summary>
    /// <param name="operation">The expression.</param>
    /// <returns>Whether it is free of side effects.</returns>
    private static bool IsSideEffectFree(IOperation operation)
    {
        var current = operation;
        while (ValueMember(current) is { } member)
        {
            // A static member has no instance, so nothing before it is evaluated.
            if (member.Instance is not { } instance)
            {
                return true;
            }

            current = instance;
        }

        return current is ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation;
    }

    /// <summary>Gets the member an expression reads when it is a field or a property without arguments.</summary>
    /// <param name="operation">The expression.</param>
    /// <returns>The member reference, or <see langword="null"/> for another expression.</returns>
    private static IMemberReferenceOperation? ValueMember(IOperation operation) => operation switch
    {
        IFieldReferenceOperation field => field,
        IPropertyReferenceOperation { Arguments.IsEmpty: true } property => property,
        _ => null,
    };

    /// <summary>Gets the trivia inside a statement: all of it but the leading trivia of its first token and the trailing
    /// trivia of its last, which the fix keeps.</summary>
    /// <param name="statement">The statement.</param>
    /// <returns>The trivia.</returns>
    private static IEnumerable<SyntaxTrivia> Inside(SyntaxNode statement)
        => statement.DescendantTrivia().Where(trivia => statement.Span.Contains(trivia.Span));

    /// <summary>Gets the text that calls <c>Assert.That</c>: the tokens of the called expression up to its type
    /// arguments, without the white space and line breaks between them.</summary>
    /// <param name="that">The <c>Assert.That</c> invocation.</param>
    /// <returns><c>Assert.That</c> as written, or <c>That</c> under a <c>using static</c>, on one line.</returns>
    private static string Callee(SyntaxNode that)
        => string.Concat(that.ChildNodes().First().DescendantTokens()
            .TakeWhile(static token => !token.IsKind(SyntaxKind.LessThanToken))
            .Select(static token => token.Text));
}
