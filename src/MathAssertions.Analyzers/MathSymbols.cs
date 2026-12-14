using System;
using System.Linq;
using Microsoft.CodeAnalysis;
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

    /// <summary>Resolves the symbols of <paramref name="compilation"/>.</summary>
    /// <param name="compilation">The compilation being analyzed.</param>
    private MathSymbols(Compilation compilation)
    {
        Assert = compilation.GetTypeByMetadataName("TUnit.Assertions.Assert");
        ToleranceBasedEquals = compilation.GetTypeByMetadataName("TUnit.Assertions.Conditions.ToleranceBasedEqualsAssertion`2");
        ScalarAssertions = compilation.GetTypesByMetadataName("TUnit.Assertions.Extensions.ScalarAssertions")
            .FirstOrDefault(static type => string.Equals(type.ContainingAssembly.Name, AdapterAssembly, StringComparison.Ordinal));
        Vector2 = compilation.GetTypeByMetadataName("System.Numerics.Vector2");
        Vector3 = compilation.GetTypeByMetadataName("System.Numerics.Vector3");
        Vector4 = compilation.GetTypeByMetadataName("System.Numerics.Vector4");
        Quaternion = compilation.GetTypeByMetadataName("System.Numerics.Quaternion");
    }

    /// <summary>Gets TUnit's <c>Assert</c>.</summary>
    public INamedTypeSymbol? Assert { get; }

    /// <summary>Gets TUnit's <c>ToleranceBasedEqualsAssertion&lt;TValue, TTolerance&gt;</c>, which declares <c>Within</c>.</summary>
    public INamedTypeSymbol? ToleranceBasedEquals { get; }

    /// <summary>Gets the class that TUnit's generator writes into MathAssertions.TUnit for the scalar assertions, which
    /// declares the <c>IsApproximatelyEqualTo</c> extensions of <c>IAssertionSource&lt;double&gt;</c> and
    /// <c>IAssertionSource&lt;float&gt;</c>.</summary>
    public INamedTypeSymbol? ScalarAssertions { get; }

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

    /// <summary>Skips the conversions around an operation.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The first operation that is not a conversion.</returns>
    public static IOperation SkipConversions(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>Gets the value passed to the parameter at <paramref name="ordinal"/> of the invoked method; for an extension
    /// method, ordinal 0 is the receiver.</summary>
    /// <param name="invocation">The invocation.</param>
    /// <param name="ordinal">The ordinal of a parameter the call passes explicitly.</param>
    /// <returns>The value of the argument.</returns>
    public static IOperation Argument(IInvocationOperation invocation, int ordinal)
    {
        var parameter = invocation.TargetMethod.Parameters[ordinal];
        return invocation.Arguments.First(argument => Is(argument.Parameter, parameter)).Value;
    }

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
