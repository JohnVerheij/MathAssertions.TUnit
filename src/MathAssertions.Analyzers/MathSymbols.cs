using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace MathAssertions.Analyzers;

/// <summary>
/// The types and members the analyzer recognizes, resolved once per compilation. A type the compilation does not
/// reference (TUnit, MathAssertions.TUnit) is <see langword="null"/>; every comparison with it is then false, so the rule
/// stays silent.
/// </summary>
internal sealed class MathSymbols
{
    /// <summary>The name of the assembly whose generated scalar <c>IsApproximatelyEqualTo</c> the rule recognizes.</summary>
    private const string AdapterAssembly = "MathAssertions.TUnit";

    /// <summary>The names of the methods of <c>System.Math</c> and <c>System.MathF</c> whose <see langword="float"/> and
    /// <see langword="double"/> overloads cannot throw (see <see cref="CannotThrow"/>), as their documentation and source
    /// show for .NET 10 and .NET 11.</summary>
    private static readonly ImmutableHashSet<string> NonThrowingMathMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Abs",
        "Acos",
        "Acosh",
        "Asin",
        "Asinh",
        "Atan",
        "Atan2",
        "Atanh",
        "BitDecrement",
        "BitIncrement",
        "Cbrt",
        "Ceiling",
        "CopySign",
        "Cos",
        "Cosh",
        "Exp",
        "Floor",
        "FusedMultiplyAdd",
        "IEEERemainder",
        "ILogB",
        "Log",
        "Log10",
        "Log2",
        "Max",
        "MaxMagnitude",
        "Min",
        "MinMagnitude",
        "Pow",
        "ReciprocalEstimate",
        "ReciprocalSqrtEstimate",
        "Round",
        "Sin",
        "Sinh",
        "Sqrt",
        "Tan",
        "Tanh",
        "Truncate");

    /// <summary>Resolves the symbols of <paramref name="compilation"/>.</summary>
    /// <param name="compilation">The compilation being analyzed.</param>
    private MathSymbols(Compilation compilation)
    {
        Assert = compilation.GetTypeByMetadataName("TUnit.Assertions.Assert");
        AssertionsAssembly = Assert?.ContainingAssembly;
        MultipleScope = Assert?.GetMembers("Multiple").OfType<IMethodSymbol>().FirstOrDefault()?.ReturnType;
        ToleranceBasedEquals = compilation.GetTypeByMetadataName("TUnit.Assertions.Conditions.ToleranceBasedEqualsAssertion`2");
        ScalarAssertions = compilation.GetTypesByMetadataName("TUnit.Assertions.Extensions.ScalarAssertions")
            .FirstOrDefault(static type => string.Equals(type.ContainingAssembly.Name, AdapterAssembly, StringComparison.Ordinal));
        Adapter = ScalarAssertions?.ContainingAssembly;
        SystemMath = compilation.GetTypeByMetadataName("System.Math");
        SystemMathF = compilation.GetTypeByMetadataName("System.MathF");
        Vector2 = compilation.GetTypeByMetadataName("System.Numerics.Vector2");
        Vector3 = compilation.GetTypeByMetadataName("System.Numerics.Vector3");
        Vector4 = compilation.GetTypeByMetadataName("System.Numerics.Vector4");
        Quaternion = compilation.GetTypeByMetadataName("System.Numerics.Quaternion");
    }

    /// <summary>Gets TUnit's <c>Assert</c>.</summary>
    public INamedTypeSymbol? Assert { get; }

    /// <summary>Gets the assembly of TUnit's assertions, which declares <c>Assert</c> and the <c>IsEqualTo</c> extensions
    /// that return an assertion with <c>Within</c>.</summary>
    public IAssemblySymbol? AssertionsAssembly { get; }

    /// <summary>Gets the type TUnit's <c>Assert.Multiple</c> returns, <c>System.IDisposable</c>: a resource of this type
    /// may be its scope.</summary>
    public ITypeSymbol? MultipleScope { get; }

    /// <summary>Gets TUnit's <c>ToleranceBasedEqualsAssertion&lt;TValue, TTolerance&gt;</c>, which declares <c>Within</c>.</summary>
    public INamedTypeSymbol? ToleranceBasedEquals { get; }

    /// <summary>Gets the class that TUnit's generator writes into MathAssertions.TUnit for the scalar assertions, which
    /// declares the <c>IsApproximatelyEqualTo</c> extensions of <c>IAssertionSource&lt;double&gt;</c> and
    /// <c>IAssertionSource&lt;float&gt;</c>.</summary>
    public INamedTypeSymbol? ScalarAssertions { get; }

    /// <summary>Gets the MathAssertions.TUnit assembly, whose generated <c>IsApproximatelyEqualTo</c> extensions the code fix
    /// calls.</summary>
    public IAssemblySymbol? Adapter { get; }

    /// <summary>Gets <c>System.Math</c>.</summary>
    public INamedTypeSymbol? SystemMath { get; }

    /// <summary>Gets <c>System.MathF</c>.</summary>
    public INamedTypeSymbol? SystemMathF { get; }

    /// <summary>Gets <c>System.Numerics.Vector2</c>.</summary>
    public INamedTypeSymbol? Vector2 { get; }

    /// <summary>Gets <c>System.Numerics.Vector3</c>.</summary>
    public INamedTypeSymbol? Vector3 { get; }

    /// <summary>Gets <c>System.Numerics.Vector4</c>.</summary>
    public INamedTypeSymbol? Vector4 { get; }

    /// <summary>Gets <c>System.Numerics.Quaternion</c>.</summary>
    public INamedTypeSymbol? Quaternion { get; }

    /// <summary>Resolves the symbols of <paramref name="compilation"/>.</summary>
    /// <param name="compilation">The compilation being analyzed.</param>
    /// <returns>The symbols.</returns>
    public static MathSymbols Create(Compilation compilation) => new(compilation);

    /// <summary>Whether two symbols are the same symbol.</summary>
    /// <param name="symbol">The symbol to test.</param>
    /// <param name="expected">The expected symbol; <see langword="null"/> matches nothing.</param>
    /// <returns>Whether they are equal.</returns>
    public static bool Is(ISymbol? symbol, ISymbol? expected)
        => expected is not null && SymbolEqualityComparer.Default.Equals(symbol, expected);

    /// <summary>Skips the conversions around an operation that run no code of their own and cannot throw: the implicit
    /// ones, such as the one of <c>Assert.That(...)</c> to the interface an assertion is declared on, also when the code
    /// writes it as a cast. A cast that C# has no implicit conversion for can throw, a conversion by a user-defined operator
    /// calls that operator, and a conversion from <see langword="dynamic"/> can call one at run time, so none of these is
    /// skipped.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The first operation that is not such a conversion.</returns>
    public static IOperation SkipImplicitConversions(IOperation operation)
    {
        while (operation is IConversionOperation { OperatorMethod: null } conversion
            && conversion.GetConversion() is { IsImplicit: true, IsDynamic: false })
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>Gets the value passed to the parameter at <paramref name="ordinal"/> of the invoked method; for an extension
    /// method, ordinal 0 is the receiver.</summary>
    /// <param name="invocation">The invocation.</param>
    /// <param name="ordinal">The ordinal of a parameter.</param>
    /// <returns>The value of the argument, or <see langword="null"/> when the method has no parameter at
    /// <paramref name="ordinal"/> or the call has no argument for it.</returns>
    public static IOperation? Argument(IInvocationOperation invocation, int ordinal)
    {
        // Out of range, the parameter is null, which matches no argument.
        var parameter = invocation.TargetMethod.Parameters.ElementAtOrDefault(ordinal);
        return invocation.Arguments.FirstOrDefault(argument => Is(argument.Parameter, parameter))?.Value;
    }

    /// <summary>Whether a call passes at most <paramref name="count"/> arguments, the receiver of an extension method
    /// included, and leaves every other parameter to its default value, such as the text of an argument that the
    /// compiler fills in for a parameter marked with <c>CallerArgumentExpression</c>.</summary>
    /// <param name="invocation">The invocation.</param>
    /// <param name="count">The number of arguments the call may pass.</param>
    /// <returns>Whether it passes no more than that.</returns>
    public static bool PassesAtMost(IInvocationOperation invocation, int count)
        => !invocation.Arguments.Where(static argument => argument.ArgumentKind is ArgumentKind.Explicit).Skip(count).Any();

    /// <summary>Whether <paramref name="method"/> is TUnit's <c>Assert.That</c>.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether it is.</returns>
    public bool IsAssertThat(IMethodSymbol method)
        => string.Equals(method.Name, "That", StringComparison.Ordinal) && Is(method.ContainingType, Assert);

    /// <summary>Whether <paramref name="method"/> is TUnit's <c>Assert.Multiple</c>, whose scope collects the failures
    /// of the assertions in it instead of stopping at the first.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether it is.</returns>
    public bool IsAssertMultiple(IMethodSymbol method)
        => string.Equals(method.Name, "Multiple", StringComparison.Ordinal) && Is(method.ContainingType, Assert);

    /// <summary>Whether <paramref name="method"/> is an <c>IsEqualTo</c> of TUnit's own, whose second parameter (after the
    /// source) is the expected value; an extension of the same name that a project declares is not.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether it is.</returns>
    public bool IsTUnitIsEqualTo(IMethodSymbol method)
        => string.Equals(method.Name, "IsEqualTo", StringComparison.Ordinal) && Is(method.ContainingAssembly, AssertionsAssembly);

    /// <summary>Whether <paramref name="method"/> is the absolute-tolerance <c>Within</c> of TUnit's numeric
    /// <c>IsEqualTo</c>.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether it is.</returns>
    public bool IsWithin(IMethodSymbol method)
        => string.Equals(method.Name, "Within", StringComparison.Ordinal)
            && Is(method.ContainingType.OriginalDefinition, ToleranceBasedEquals);

    /// <summary>Whether <paramref name="method"/> is MathAssertions' scalar <c>IsApproximatelyEqualTo</c> of a
    /// <see langword="double"/> or a <see langword="float"/>.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether it is.</returns>
    public bool IsScalarApproximatelyEqualTo(IMethodSymbol method)
        => string.Equals(method.Name, "IsApproximatelyEqualTo", StringComparison.Ordinal)
            && Is(method.ContainingType, ScalarAssertions);

    /// <summary>Whether <paramref name="method"/> is a method of <c>System.Math</c> or <c>System.MathF</c>, which compute
    /// their result from their arguments alone and change nothing but the arguments they take by reference.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether it is.</returns>
    public bool IsMathMethod(IMethodSymbol method)
        => Is(method.ContainingType, SystemMath) || Is(method.ContainingType, SystemMathF);

    /// <summary>Whether a method of <c>System.Math</c> or <c>System.MathF</c> cannot throw, whatever its arguments: one of
    /// <see cref="NonThrowingMathMethods"/> whose parameters are all <see langword="float"/> or
    /// <see langword="double"/>. These return NaN or an infinity where a value is out of their domain. The other
    /// overloads of those names can throw (<c>Abs(int.MinValue)</c> overflows, <c>Round(x, digits)</c> rejects digits
    /// out of range, <c>Round(x, mode)</c> an undefined mode), and so can <c>Clamp</c> (<see cref="ArgumentException"/> when <c>min &gt; max</c>) and <c>Sign</c>
    /// of a <see langword="float"/> or <see langword="double"/> (<see cref="ArithmeticException"/> for NaN).</summary>
    /// <param name="mathMethod">A method of <c>System.Math</c> or <c>System.MathF</c> (see <see cref="IsMathMethod"/>).</param>
    /// <returns>Whether it cannot.</returns>
    public static bool CannotThrow(IMethodSymbol mathMethod)
        => NonThrowingMathMethods.Contains(mathMethod.Name)
            && mathMethod.Parameters.All(static parameter => IsFloatingPoint(parameter.Type.SpecialType));

    /// <summary>Gets the special type of a type.</summary>
    /// <param name="type">The type, or <see langword="null"/> for an operation without one.</param>
    /// <returns>Its special type, or <see cref="SpecialType.None"/> for no type.</returns>
    public static SpecialType SpecialTypeOf(ITypeSymbol? type) => type?.SpecialType ?? SpecialType.None;

    /// <summary>Whether a type is <see langword="float"/> or <see langword="double"/>.</summary>
    /// <param name="type">The special type of the type.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsFloatingPoint(SpecialType type) => type is SpecialType.System_Single or SpecialType.System_Double;

    /// <summary>Whether a type is one of C#'s integral types: <see langword="sbyte"/>, <see langword="byte"/>,
    /// <see langword="short"/>, <see langword="ushort"/>, <see langword="int"/>, <see langword="uint"/>,
    /// <see langword="long"/>, <see langword="ulong"/>, <see langword="nint"/>, <see langword="nuint"/> or
    /// <see langword="char"/>.</summary>
    /// <param name="type">The special type of the type.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsInteger(SpecialType type)
        => type is SpecialType.System_SByte or SpecialType.System_Byte
            or SpecialType.System_Int16 or SpecialType.System_UInt16
            or SpecialType.System_Int32 or SpecialType.System_UInt32
            or SpecialType.System_Int64 or SpecialType.System_UInt64
            or SpecialType.System_IntPtr or SpecialType.System_UIntPtr
            or SpecialType.System_Char;

    /// <summary>Whether a <see langword="float"/> holds every value of an integral type: one of at most 16 bits.</summary>
    /// <param name="type">The special type of the type.</param>
    /// <returns>Whether it does.</returns>
    public static bool IsExactAsFloat(SpecialType type)
        => type is SpecialType.System_SByte or SpecialType.System_Byte
            or SpecialType.System_Int16 or SpecialType.System_UInt16
            or SpecialType.System_Char;

    /// <summary>Gets the components of a <c>System.Numerics</c> type that has a single-assertion form.</summary>
    /// <param name="type">The type of the asserted value.</param>
    /// <returns><c>XY</c> for <c>Vector2</c>, <c>XYZ</c> for <c>Vector3</c>, <c>XYZW</c> for <c>Vector4</c> and
    /// <c>Quaternion</c>, <see langword="null"/> for any other type.</returns>
    public string? NumericsComponents(ITypeSymbol? type)
    {
        if (Is(type, Vector2))
        {
            return "XY";
        }

        if (Is(type, Vector3))
        {
            return "XYZ";
        }

        return Is(type, Vector4) || Is(type, Quaternion) ? "XYZW" : null;
    }
}
