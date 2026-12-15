using System;
using System.Collections.Generic;
using System.Globalization;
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
/// <c>await Assert.That(R.C).IsApproximatelyEqualTo(e, t);</c> (MathAssertions' scalar overloads), or a static call of
/// either method that reads the source first (see <see cref="ReadsTheSourceFirst"/>). <c>R</c> is free of side
/// effects (a local, a parameter, <see langword="this"/>, or a chain of fields and properties without arguments, a
/// property getter taken to be free of side effects, as the .NET design guidelines require), <c>C</c> is <c>X</c>,
/// <c>Y</c>, <c>Z</c> or <c>W</c>, and <c>t</c> has no side effects (see <see cref="ValueEvaluator"/>), so that one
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
    /// <param name="tolerance">The tolerance.</param>
    private ComponentAssertion(
        StatementSyntax statement,
        IOperation operation,
        string that,
        ExpressionSyntax receiver,
        ITypeSymbol? receiverType,
        string component,
        IOperation expected,
        IOperation tolerance)
    {
        Statement = statement;
        Operation = operation;
        That = that;
        Receiver = receiver;
        ReceiverType = receiverType;
        Component = component;
        ExpectedOperation = expected;
        ToleranceOperation = tolerance;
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

    /// <summary>Gets the expected value of the component, whose evaluation (see <see cref="ValueEvaluator"/>) tells whether
    /// the fix may evaluate it in another order and before the checks of the statements before it.</summary>
    public IOperation ExpectedOperation { get; }

    /// <summary>Gets the expression of the expected value of the component (see <see cref="AsWritten"/>).</summary>
    public ExpressionSyntax Expected => AsWritten(ExpectedOperation);

    /// <summary>Gets the tolerance, which has no side effects (see <see cref="ValueEvaluator"/>).</summary>
    public IOperation ToleranceOperation { get; }

    /// <summary>Gets the expression of the tolerance (see <see cref="AsWritten"/>).</summary>
    public ExpressionSyntax Tolerance => AsWritten(ToleranceOperation);

    /// <summary>Gets a value indicating whether the statement evaluates the tolerance before the expected value: C#
    /// evaluates arguments in the order they are written, and named arguments can put the tolerance first
    /// (<c>IsApproximatelyEqualTo(tolerance: t, expected: e)</c>), where the single assertion evaluates it last.</summary>
    public bool EvaluatesToleranceFirst => Tolerance.SpanStart < Expected.SpanStart;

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
            || !ReadsTheSourceFirst(source, expected, tolerance)
            // Each statement evaluates the tolerance, the first one before any check, so it may throw, but the fix
            // evaluates it once.
            || new ValueEvaluator(model, symbols, statement.SpanStart, cancellationToken).Evaluate(tolerance) is Evaluation.HasSideEffects
            || IsRoundedToFloat(tolerance)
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
            expected,
            tolerance);
    }

    /// <summary>Whether a statement reads its source, <c>Assert.That(R.C)</c>, before it evaluates the expected value and
    /// the tolerance, as the single assertion reads <c>R</c> first. The extension form always does; a static call of
    /// <c>IsEqualTo</c> or <c>IsApproximatelyEqualTo</c> does when it passes the source first, as C# evaluates arguments
    /// in the order they are written. One that passes the expected value or the tolerance before the source, by name,
    /// evaluates them first, so a read of <c>R</c> that throws (<c>maybe.Value</c> without a value) would take the place
    /// of their exception.</summary>
    /// <param name="source">The source.</param>
    /// <param name="expected">The expected value.</param>
    /// <param name="tolerance">The tolerance.</param>
    /// <returns>Whether it does.</returns>
    private static bool ReadsTheSourceFirst(IOperation source, IOperation expected, IOperation tolerance)
        => source.Syntax.SpanStart < expected.Syntax.SpanStart && source.Syntax.SpanStart < tolerance.Syntax.SpanStart;

    /// <summary>Gets the expression of an argument's value as written, without the parentheses around it. Not the syntax of
    /// the operation: <c>checked(a + 1)</c> has no operation of its own, only a mark on the operations in it, so that
    /// syntax is <c>a + 1</c>, which overflows in another way.</summary>
    /// <param name="value">The value of an argument written in the statement.</param>
    /// <returns>The expression.</returns>
    private static ExpressionSyntax AsWritten(IOperation value)
    {
        var expression = value.Syntax.FirstAncestorOrSelf<ArgumentSyntax>()!.Expression;
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression;
    }

    /// <summary>Whether a statement rounds its tolerance: it converts an integer to <see langword="float"/>, which may not
    /// hold it. The single assertion on a <c>System.Numerics</c> value takes the tolerance as a <see langword="double"/>,
    /// which holds more of its digits, so it would accept another difference (16777217 is 16777216 as a
    /// <see langword="float"/>). An integer of at most 16 bits is never rounded, and of a constant the value tells. A cast
    /// to <see langword="float"/> in the statement is part of the tolerance, which the fix writes as written.</summary>
    /// <param name="tolerance">The tolerance, with the conversion to the type of the parameter.</param>
    /// <returns>Whether it may be rounded.</returns>
    private static bool IsRoundedToFloat(IOperation tolerance)
    {
        if (tolerance is not IConversionOperation { IsImplicit: true, Type.SpecialType: SpecialType.System_Single, Operand: var integer }
            || MathSymbols.IsExactAsFloat(MathSymbols.SpecialTypeOf(integer.Type)))
        {
            return false;
        }

        return integer.ConstantValue is not { HasValue: true, Value: IConvertible constant }
            || !IsExactAsFloat(constant.ToDecimal(CultureInfo.InvariantCulture));
    }

    /// <summary>Whether a <see langword="float"/> holds an integer exactly: one of at most 24 bits, or one that is after
    /// dividing it by a power of two.</summary>
    /// <param name="integer">The integer.</param>
    /// <returns>Whether it does.</returns>
    private static bool IsExactAsFloat(decimal integer)
    {
        const decimal Largest = 1 << 24;
        var magnitude = Math.Abs(integer);
        while (magnitude > Largest && magnitude % 2 is 0)
        {
            magnitude /= 2;
        }

        return magnitude <= Largest;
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

    /// <summary>Whether a statement can be a component assertion by its syntax alone: <c>await e.Within(...);</c> or
    /// <c>await e.IsApproximatelyEqualTo(...);</c> without a syntax error. A block with fewer than two such statements has
    /// no group, and costs no semantic analysis.</summary>
    /// <param name="node">A child of a block: a statement, or one of its braces.</param>
    /// <returns>Whether it can.</returns>
    public static bool IsCandidate(SyntaxNode? node) => Awaited(node) is not null;

    /// <summary>Gets the call that a statement <c>await e.Within(...);</c> or <c>await e.IsApproximatelyEqualTo(...);</c>
    /// awaits, by the syntax alone, so that no other statement costs semantic analysis. A statement with a syntax error,
    /// such as code being typed, is left alone.</summary>
    /// <param name="node">The statement, or another node.</param>
    /// <returns>The call, or <see langword="null"/> for another node or a statement with a syntax error.</returns>
    private static InvocationExpressionSyntax? Awaited(SyntaxNode? node)
        => node is ExpressionStatementSyntax
        {
            Expression: AwaitExpressionSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call },
            ContainsDiagnostics: false,
        }
            && IsAssertionName(access.Name.Identifier.ValueText)
            ? call
            : null;

    /// <summary>Whether a method name is one of the awaited calls of the two assertion forms.</summary>
    /// <param name="name">The name of the called method.</param>
    /// <returns>Whether it is <c>Within</c> or <c>IsApproximatelyEqualTo</c>.</returns>
    private static bool IsAssertionName(string name)
        => string.Equals(name, "Within", StringComparison.Ordinal) || string.Equals(name, "IsApproximatelyEqualTo", StringComparison.Ordinal);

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
            || !ValueEvaluator.IsSideEffectFree(receiver))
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
        => MathSymbols.SkipImplicitConversions(source) is IInvocationOperation that
            && symbols.IsAssertThat(that.TargetMethod)
            && MathSymbols.PassesAtMost(that, 1)
            ? that
            : null;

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
