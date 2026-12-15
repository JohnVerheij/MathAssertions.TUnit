using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace MathAssertions.Analyzers;

/// <summary>
/// Tells what evaluating a value can do (see <see cref="Evaluation"/>), from the operations in it.
/// <para>A value has no side effects when it is a constant, a read (see <see cref="IsSideEffectFree"/>), a conversion
/// other than a user-defined one or one from <see langword="dynamic"/>, a built-in operator, or a method of
/// <c>System.Math</c> or <c>System.MathF</c> that takes every argument by value, each on values without side effects. A
/// user-defined operator or conversion is a call, and a conversion from <see langword="dynamic"/> can call one.</para>
/// <para>Such a value cannot throw when every part of it cannot: a constant, which the compiler computed; a read whose
/// every member access is on a value that cannot be <see langword="null"/> (see <see cref="IsNotNull"/>); a conversion
/// and a built-in operator that cannot throw (see <see cref="ConversionEvaluation"/> and the two
/// <c>OperatorEvaluation</c> methods); and a method of <see cref="MathSymbols.CannotThrow"/>. A property getter is taken
/// not to throw, as it is taken to be free of side effects: the .NET design guidelines ask getters not to throw. A read
/// of a static member can run its type's static constructor, which is taken to be free of side effects in the same way,
/// and not to throw, as the guidelines ask of static constructors.</para>
/// </summary>
internal readonly struct ValueEvaluator
{
    /// <summary>The semantic model of the tree, whose nullable analysis tells whether a value can be
    /// <see langword="null"/>.</summary>
    private readonly SemanticModel _model;

    /// <summary>The symbols of the compilation.</summary>
    private readonly MathSymbols _symbols;

    /// <summary>The analysis token.</summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>The position of the statement before which nullable analysis is asked what it knows.</summary>
    private readonly int _knownBefore;

    /// <summary>Initializes a new instance of the <see cref="ValueEvaluator"/> struct.</summary>
    /// <param name="model">The semantic model of the tree.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    /// <param name="knownBefore">The position of the statement before which nullable analysis is asked what it knows
    /// (see <see cref="IsNotNull"/>).</param>
    /// <param name="cancellationToken">The analysis token.</param>
    public ValueEvaluator(SemanticModel model, MathSymbols symbols, int knownBefore, CancellationToken cancellationToken)
    {
        _model = model;
        _symbols = symbols;
        _knownBefore = knownBefore;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Whether evaluating an expression once instead of several times cannot change what a test does: a local, a
    /// parameter, <see langword="this"/>, or a field or a property without arguments of such an expression or of a
    /// type. A property getter is taken to be free of side effects, as the .NET design guidelines require. The chain is
    /// walked in a loop, from the last member to its root.</summary>
    /// <param name="operation">The expression.</param>
    /// <returns>Whether it is free of side effects.</returns>
    public static bool IsSideEffectFree(IOperation operation)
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

    /// <summary>Whether a value of a type cannot be <see langword="null"/>: the type is a value type other than
    /// <c>Nullable&lt;T&gt;</c>.</summary>
    /// <param name="type">The type, or <see langword="null"/> for an operation without one.</param>
    /// <returns>Whether it cannot.</returns>
    public static bool IsNonNullableValueType(ITypeSymbol? type)
        => type is { IsValueType: true } && type.OriginalDefinition.SpecialType is not SpecialType.System_Nullable_T;

    /// <summary>Tells what evaluating a value can do.</summary>
    /// <param name="value">The tolerance, the expected value, or a part of one.</param>
    /// <returns>The most it can do.</returns>
    public Evaluation Evaluate(IOperation value)
    {
        if (value.ConstantValue.HasValue)
        {
            return Evaluation.CannotThrow;
        }

        return value switch
        {
            IConversionOperation conversion => Weakest(ConversionEvaluation(conversion), [conversion.Operand]),
            IUnaryOperation { OperatorMethod: null } unary => Weakest(OperatorEvaluation(unary), [unary.Operand]),
            IBinaryOperation { OperatorMethod: null } binary => Weakest(OperatorEvaluation(binary), [binary.LeftOperand, binary.RightOperand]),
            // A user-defined operator is a call.
            IUnaryOperation or IBinaryOperation => Evaluation.HasSideEffects,
            IInvocationOperation call => CallEvaluation(call),
            _ => ReadEvaluation(value),
        };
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

    /// <summary>Tells what a conversion itself can do. A user-defined one calls its operator, and one from
    /// <see langword="dynamic"/> can call one. Of the others, one to the same type and a numeric one that cannot throw
    /// (see <see cref="IsNumericThatCannotThrow"/>) cannot throw; any other counts as one that can, such as a
    /// <c>Nullable&lt;T&gt;</c> cast to its value type, which throws <see cref="System.InvalidOperationException"/>
    /// without a value, and an unboxing, which throws <see cref="System.InvalidCastException"/> or
    /// <see cref="System.NullReferenceException"/>.</summary>
    /// <param name="conversion">The conversion.</param>
    /// <returns>What it can do, apart from its operand.</returns>
    private static Evaluation ConversionEvaluation(IConversionOperation conversion)
    {
        var kind = conversion.GetConversion();
        if (conversion.OperatorMethod is not null || kind.IsDynamic)
        {
            return Evaluation.HasSideEffects;
        }

        return kind.IsIdentity || (kind.IsNumeric && IsNumericThatCannotThrow(conversion, kind.IsImplicit))
            ? Evaluation.CannotThrow
            : Evaluation.MayThrow;
    }

    /// <summary>Whether a numeric conversion cannot throw: an implicit one (<see langword="int"/> to
    /// <see langword="float"/>); an explicit one to <see langword="float"/> or <see langword="double"/>, from
    /// <see langword="decimal"/> too, which rounds instead of overflowing; or an explicit one outside a
    /// <see langword="checked"/> context that neither starts nor ends at <see langword="decimal"/>. An explicit one to an
    /// integer type in a <see langword="checked"/> context throws <see cref="System.OverflowException"/> outside the range,
    /// and one to or from <see langword="decimal"/> throws it in either context.</summary>
    /// <param name="conversion">The numeric conversion.</param>
    /// <param name="isImplicit">Whether the conversion is implicit.</param>
    /// <returns>Whether it cannot.</returns>
    private static bool IsNumericThatCannotThrow(IConversionOperation conversion, bool isImplicit)
    {
        var to = MathSymbols.SpecialTypeOf(conversion.Type);
        return isImplicit
            || MathSymbols.IsFloatingPoint(to)
            || (!conversion.IsChecked
                && to is not SpecialType.System_Decimal
                && MathSymbols.SpecialTypeOf(conversion.Operand.Type) is not SpecialType.System_Decimal);
    }

    /// <summary>Tells what a built-in unary operator itself can do: on a <see langword="float"/> or
    /// <see langword="double"/> operand it cannot throw, nor on an integer one, except unary <c>-</c> in a
    /// <see langword="checked"/> context, where <c>-int.MinValue</c> overflows (the only unary operator the compiler marks
    /// as checked). On any other operand, such as a <see langword="decimal"/>, it is taken to throw.</summary>
    /// <param name="unary">The operator.</param>
    /// <returns>What it can do, apart from its operand.</returns>
    private static Evaluation OperatorEvaluation(IUnaryOperation unary)
    {
        var operand = MathSymbols.SpecialTypeOf(unary.Operand.Type);
        return MathSymbols.IsFloatingPoint(operand) || (MathSymbols.IsInteger(operand) && !unary.IsChecked)
            ? Evaluation.CannotThrow
            : Evaluation.MayThrow;
    }

    /// <summary>Tells what a built-in binary operator itself can do. On <see langword="float"/> and
    /// <see langword="double"/> operands it cannot throw: a division by zero gives infinity or NaN. On integers it cannot
    /// throw either, except <c>/</c> and <c>%</c> (<see cref="System.DivideByZeroException"/> for a zero divisor,
    /// <see cref="System.OverflowException"/> for <c>int.MinValue / -1</c>) and an operator that overflows in a
    /// <see langword="checked"/> context (<c>+</c>, <c>-</c>, <c>*</c>). On any other operands, such as
    /// <see langword="decimal"/> ones, which throw on overflow, it is taken to throw. The left operand tells the type: the
    /// operands of a built-in operator have the same type, but for the count of a shift, which cannot throw.</summary>
    /// <param name="binary">The operator.</param>
    /// <returns>What it can do, apart from its operands.</returns>
    private static Evaluation OperatorEvaluation(IBinaryOperation binary)
    {
        var operands = MathSymbols.SpecialTypeOf(binary.LeftOperand.Type);
        return MathSymbols.IsFloatingPoint(operands)
            || (MathSymbols.IsInteger(operands)
                && !binary.IsChecked
                && binary.OperatorKind is not (BinaryOperatorKind.Divide or BinaryOperatorKind.Remainder))
            ? Evaluation.CannotThrow
            : Evaluation.MayThrow;
    }

    /// <summary>Tells what a call can do: a method of <c>System.Math</c> or <c>System.MathF</c> that takes every argument
    /// by value has no side effects, and cannot throw when it is one of <see cref="MathSymbols.CannotThrow"/>; any other
    /// call can have side effects.</summary>
    /// <param name="call">The call.</param>
    /// <returns>What it can do, its arguments included.</returns>
    private Evaluation CallEvaluation(IInvocationOperation call)
    {
        var method = call.TargetMethod;
        if (!_symbols.IsMathMethod(method) || !method.Parameters.All(static parameter => parameter.RefKind is RefKind.None))
        {
            return Evaluation.HasSideEffects;
        }

        return Weakest(
            MathSymbols.CannotThrow(method) ? Evaluation.CannotThrow : Evaluation.MayThrow,
            call.Arguments.Select(static argument => argument.Value));
    }

    /// <summary>Tells what a read can do: one that is not free of side effects (see <see cref="IsSideEffectFree"/>) has
    /// them, and one that reads a member of a value that can be <see langword="null"/> (see <see cref="IsNotNull"/>) can
    /// throw.</summary>
    /// <param name="read">The read, or another operation.</param>
    /// <returns>What it can do.</returns>
    private Evaluation ReadEvaluation(IOperation read)
    {
        if (!IsSideEffectFree(read))
        {
            return Evaluation.HasSideEffects;
        }

        for (var current = read; ValueMember(current) is { Instance: { } instance }; current = instance)
        {
            if (!IsNotNull(instance))
            {
                return Evaluation.MayThrow;
            }
        }

        return Evaluation.CannotThrow;
    }

    /// <summary>Gets the nullable annotation that a local, a parameter, a field or a property is declared with.</summary>
    /// <param name="read">The read of one of them, or another operation.</param>
    /// <returns>The annotation, or <c>None</c> for another operation, as for a declaration without nullable
    /// annotations.</returns>
    public static NullableAnnotation DeclaredAnnotation(IOperation read) => read switch
    {
        ILocalReferenceOperation local => local.Local.NullableAnnotation,
        IParameterReferenceOperation parameter => parameter.Parameter.NullableAnnotation,
        IFieldReferenceOperation field => field.Field.NullableAnnotation,
        IPropertyReferenceOperation property => property.Property.NullableAnnotation,
        _ => NullableAnnotation.None,
    };

    /// <summary>Whether reading a member of an instance cannot throw for want of a value: the instance is
    /// <see langword="this"/>, a value of a value type other than <c>Nullable&lt;T&gt;</c>, or a value declared with
    /// nullable annotations that the compiler's nullable analysis knows is not <see langword="null"/> before the statement
    /// at <see cref="_knownBefore"/>. A reference that can be <see langword="null"/> throws
    /// <see cref="System.NullReferenceException"/>, and the <c>Value</c> of a <c>Nullable&lt;T&gt;</c> without one throws
    /// <see cref="System.InvalidOperationException"/>. Where nullable analysis is off it knows nothing; and a reference
    /// declared without annotations (where they are off, or in an assembly built without them) is oblivious: the analysis
    /// reports it as not <see langword="null"/> without knowing it. The flow state is otherwise taken as given, though the
    /// analysis does not track everything: a value of an unannotated API stored in an annotated local, a local set to
    /// <see langword="null"/> after a lambda that reads it is created, a field that a call sets to <see langword="null"/>
    /// after a check.</summary>
    /// <param name="instance">The instance of a field or property read.</param>
    /// <returns>Whether it cannot.</returns>
    private bool IsNotNull(IOperation instance)
        => instance is IInstanceReferenceOperation
            || IsNonNullableValueType(instance.Type)
            || (DeclaredAnnotation(instance) is not NullableAnnotation.None && FlowState(instance) is NullableFlowState.NotNull);

    /// <summary>Gets the expression of a value as written: with the parentheses and the <c>!</c> around it, which have no
    /// operation of their own, so that a value marked not <see langword="null"/> with <c>!</c> stays marked.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The outermost expression that is only the value.</returns>
    private static SyntaxNode AsWritten(IOperation value)
    {
        var node = value.Syntax;
        while (node.Parent is ParenthesizedExpressionSyntax || node.Parent.IsKind(SyntaxKind.SuppressNullableWarningExpression))
        {
            node = node.Parent;
        }

        return node;
    }

    /// <summary>Gets what nullable analysis knows of a value before the statement at <see cref="_knownBefore"/>, by binding
    /// the value's expression, as written, there. Where the value is read, it may know more: a dereference earlier in the
    /// statements teaches it that a value is not <see langword="null"/>, but the single assertion may evaluate the read
    /// before that dereference.</summary>
    /// <param name="instance">The instance of a field or property read.</param>
    /// <returns>Its flow state.</returns>
    private NullableFlowState FlowState(IOperation instance)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        var expression = SyntaxFactory.ParseExpression(AsWritten(instance).ToString());
        return _model.GetSpeculativeTypeInfo(_knownBefore, expression, SpeculativeBindingOption.BindAsExpression).Nullability.FlowState;
    }

    /// <summary>Tells the most that an operation and its parts can do together.</summary>
    /// <param name="own">What the operation itself can do.</param>
    /// <param name="parts">Its operands or arguments.</param>
    /// <returns>The most of what any of them can do.</returns>
    private Evaluation Weakest(Evaluation own, IEnumerable<IOperation> parts)
    {
        var weakest = own;
        foreach (var part in parts)
        {
            var evaluation = Evaluate(part);
            if (evaluation < weakest)
            {
                weakest = evaluation;
            }
        }

        return weakest;
    }
}
