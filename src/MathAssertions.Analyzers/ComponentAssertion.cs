using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace MathAssertions.Analyzers;

/// <summary>
/// A statement that asserts one component of a value within a tolerance, in one of two forms:
/// <c>await Assert.That(R.C).IsEqualTo(e).Within(t);</c> (TUnit) or
/// <c>await Assert.That(R.C).IsApproximatelyEqualTo(e, t);</c> (MathAssertions' scalar overloads). <c>R</c> is free of side
/// effects (a local, a parameter, <see langword="this"/>, or a chain of fields and properties without arguments), <c>C</c>
/// is <c>X</c>, <c>Y</c>, <c>Z</c> or <c>W</c>, and <c>t</c> is a constant or free of side effects too, so that one
/// assertion on the whole value evaluates them once without changing what the test does.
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
        SyntaxNode expected,
        SyntaxNode tolerance)
    {
        Statement = statement;
        Operation = operation;
        That = that;
        Receiver = receiver;
        ReceiverType = receiverType;
        Component = component;
        Expected = expected;
        Tolerance = tolerance;
    }

    /// <summary>Gets the statement.</summary>
    public StatementSyntax Statement { get; }

    /// <summary>Gets the awaited assertion, whose ancestors tell whether it runs in an <c>Assert.Multiple</c> scope.</summary>
    public IOperation Operation { get; }

    /// <summary>Gets the text that calls <c>Assert.That</c>: <c>Assert.That</c> as written before the type arguments, or
    /// <c>That</c> under a <c>using static</c>.</summary>
    public string That { get; }

    /// <summary>Gets the expression whose component is asserted (<c>R</c>).</summary>
    public ExpressionSyntax Receiver { get; }

    /// <summary>Gets the type of <see cref="Receiver"/>.</summary>
    public ITypeSymbol? ReceiverType { get; }

    /// <summary>Gets the asserted component: <c>X</c>, <c>Y</c>, <c>Z</c> or <c>W</c>.</summary>
    public string Component { get; }

    /// <summary>Gets the expression of the expected value of the component.</summary>
    public SyntaxNode Expected { get; }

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
        if (statement is not ExpressionStatementSyntax { Expression: AwaitExpressionSyntax awaited }
            || model.GetOperation(awaited.Expression, cancellationToken) is not IInvocationOperation assertion
            || Shape(assertion, symbols) is not (var source, var expected, var tolerance)
            || ReadSource(source, symbols) is not (var that, var receiver, var access)
            || !IsStable(tolerance))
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
            tolerance.Syntax);
    }

    /// <summary>Reads the two assertion forms.</summary>
    /// <param name="assertion">The awaited invocation: <c>Within</c> or <c>IsApproximatelyEqualTo</c>.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>The source the assertion is called on (the result of <c>Assert.That</c> in a component assertion), the
    /// expected value and the tolerance; or <see langword="null"/> for another assertion.</returns>
    private static (IOperation Source, IOperation Expected, IOperation Tolerance)? Shape(IInvocationOperation assertion, MathSymbols symbols)
    {
        if (symbols.IsWithin(assertion.TargetMethod))
        {
            return assertion.Instance is IInvocationOperation isEqualTo
                && string.Equals(isEqualTo.TargetMethod.Name, "IsEqualTo", StringComparison.Ordinal)
                ? (MathSymbols.Argument(isEqualTo, 0), MathSymbols.Argument(isEqualTo, 1), MathSymbols.Argument(assertion, 0))
                : null;
        }

        return symbols.IsScalarApproximatelyEqualTo(assertion.TargetMethod)
            ? (MathSymbols.Argument(assertion, 0), MathSymbols.Argument(assertion, 1), MathSymbols.Argument(assertion, 2))
            : null;
    }

    /// <summary>Reads the source of an assertion as <c>Assert.That(R.C)</c>: TUnit's <c>Assert.That</c> on a component
    /// <c>C</c> of a receiver <c>R</c> that is free of side effects.</summary>
    /// <param name="source">The source the assertion is called on.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <returns>The <c>Assert.That</c> call, the receiver, and the member access <c>R.C</c>; or <see langword="null"/> for
    /// another source.</returns>
    private static (IInvocationOperation That, IOperation Receiver, MemberAccessExpressionSyntax Access)? ReadSource(IOperation source, MathSymbols symbols)
    {
        if (MathSymbols.SkipConversions(source) is not IInvocationOperation that
            || !symbols.IsAssertThat(that.TargetMethod)
            || MathSymbols.Argument(that, 0) is not IMemberReferenceOperation { Instance: { } receiver, Syntax: MemberAccessExpressionSyntax access } component
            || !Order.Contains(component.Member.Name, StringComparer.Ordinal)
            || !IsSideEffectFree(receiver))
        {
            return null;
        }

        return (that, receiver, access);
    }

    /// <summary>Whether a tolerance has the same value however often it is evaluated: a constant, or free of side
    /// effects.</summary>
    /// <param name="tolerance">The tolerance.</param>
    /// <returns>Whether it is stable.</returns>
    private static bool IsStable(IOperation tolerance)
        => tolerance.ConstantValue.HasValue || IsSideEffectFree(MathSymbols.SkipConversions(tolerance));

    /// <summary>Whether evaluating an expression once instead of several times cannot change what a test does: a local, a
    /// parameter, <see langword="this"/>, or a field or a property without arguments of such an expression or of a
    /// type.</summary>
    /// <param name="operation">The expression.</param>
    /// <returns>Whether it is free of side effects.</returns>
    private static bool IsSideEffectFree(IOperation operation) => operation switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation => true,
        IFieldReferenceOperation field => IsSideEffectFreeInstance(field.Instance),
        IPropertyReferenceOperation property => property.Arguments.IsEmpty && IsSideEffectFreeInstance(property.Instance),
        _ => false,
    };

    /// <summary>Whether the instance of a field or property is free of side effects; a static member has none.</summary>
    /// <param name="instance">The instance, or <see langword="null"/> for a static member.</param>
    /// <returns>Whether it is free of side effects.</returns>
    private static bool IsSideEffectFreeInstance(IOperation? instance) => instance is null || IsSideEffectFree(instance);

    /// <summary>Gets the text that calls <c>Assert.That</c>, without type arguments: the text up to the method's name, then
    /// the name.</summary>
    /// <param name="that">The <c>Assert.That</c> invocation.</param>
    /// <returns><c>Assert.That</c> as written, or <c>That</c> under a <c>using static</c>.</returns>
    private static string Callee(SyntaxNode that)
    {
        var name = that.DescendantTokens().First(static token => string.Equals(token.ValueText, "That", StringComparison.Ordinal));
        return that.ToString().Substring(0, name.SpanStart - that.SpanStart) + name.ValueText;
    }
}
