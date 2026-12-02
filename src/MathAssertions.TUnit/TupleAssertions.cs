using MathAssertions;
using TUnit.Assertions.Attributes;
using TUnit.Assertions.Core;

namespace MathAssertions.TUnit;

/// <summary>
/// Fluent tolerance assertions on component tuples, for a coordinate carried by a type that is not a
/// <see cref="System.Numerics"/> vector: <c>Assert.That((point.X, point.Y, point.Z)).IsApproximatelyEqualTo((1, 2, 3), 1e-9)</c>.
/// Each component is compared as <see cref="MathTolerance.IsApproximatelyEqual(double, double, double)"/> compares, in
/// <see langword="double"/>, so no projection to a <see langword="float"/> vector rounds the values. A failure lists the
/// actual tuple, the delta per component, and the components that exceeded the tolerance, named X, Y, Z and W, whatever
/// the tuple's own element names.
/// <para>
/// The actual tuple is all <see langword="double"/>; expected values of type <see langword="float"/>,
/// <see langword="int"/> or <see langword="long"/> convert to <see langword="double"/> (a <see langword="long"/> beyond
/// 2^53 rounds; a <see langword="decimal"/> does not convert). Components of type <see langword="float"/> go into a <see cref="System.Numerics.Vector3"/>
/// or <see cref="System.Numerics.Vector4"/>, which hold them without rounding; there is no two-component form.
/// </para>
/// </summary>
public static class TupleAssertions
{
    /// <summary>Component-wise tolerance comparison for an <c>(x, y, z)</c> tuple of <see langword="double"/>.</summary>
    [GenerateAssertion(InlineMethodBody = true)]
    public static AssertionResult IsApproximatelyEqualTo(this (double X, double Y, double Z) value, (double X, double Y, double Z) expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value, expected, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.ApproximatelyEqual(value, expected, tolerance));

    /// <summary>Component-wise tolerance comparison for an <c>(x, y, z, w)</c> tuple of <see langword="double"/>.</summary>
    [GenerateAssertion(InlineMethodBody = true)]
    public static AssertionResult IsApproximatelyEqualTo(this (double X, double Y, double Z, double W) value, (double X, double Y, double Z, double W) expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value, expected, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.ApproximatelyEqual(value, expected, tolerance));
}
