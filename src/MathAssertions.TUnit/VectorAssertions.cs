using System.Numerics;
using MathAssertions;
using TUnit.Assertions.Attributes;
using TUnit.Assertions.Core;

namespace MathAssertions.TUnit;

/// <summary>
/// Fluent <see cref="System.Numerics"/> vector assertions delegating to
/// <see cref="MathTolerance"/>. Component values widen to
/// <see cref="double"/> internally so a tight tolerance is honored at full precision.
/// </summary>
/// <remarks>
/// <para>v0.2.0 enriches failure messages with per-axis delta rendering via
/// <see cref="MathFailureMessage"/>. The boolean predicates in <see cref="MathTolerance"/>
/// remain authoritative for pass / fail; the assertion methods here return
/// <see cref="AssertionResult"/> so the generated TUnit chain surfaces the rich diagnostic
/// in the failure message rather than the previous static expectation-only template.</para>
/// </remarks>
public static class VectorAssertions
{
    /// <summary>Component-wise tolerance comparison for <see cref="Vector2"/>.</summary>
    [GenerateAssertion(InlineMethodBody = true)]
    public static AssertionResult IsApproximatelyEqualTo(this Vector2 value, Vector2 expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value, expected, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.ApproximatelyEqual(value, expected, tolerance));

    /// <summary>Component-wise tolerance comparison for <see cref="Vector3"/>.</summary>
    [GenerateAssertion(InlineMethodBody = true)]
    public static AssertionResult IsApproximatelyEqualTo(this Vector3 value, Vector3 expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value, expected, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.ApproximatelyEqual(value, expected, tolerance));

    /// <summary>Component-wise tolerance comparison for <see cref="Vector4"/>.</summary>
    [GenerateAssertion(InlineMethodBody = true)]
    public static AssertionResult IsApproximatelyEqualTo(this Vector4 value, Vector4 expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value, expected, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.ApproximatelyEqual(value, expected, tolerance));

    /// <summary>
    /// Asserts the vector's magnitude is within <paramref name="tolerance"/> of
    /// <paramref name="expected"/>. A failure names the length (the magnitude), how far it is from the expected one, and the components.
    /// </summary>
    [GenerateAssertion(
        ExpectationMessage = "to have magnitude approximately {expected} within tolerance {tolerance}",
        InlineMethodBody = true)]
    public static AssertionResult HasMagnitudeApproximately(this Vector3 value, double expected, double tolerance)
    {
        // Widen components to double before squaring so the magnitude is computed at full
        // precision; Vector3.Length() does the dot product and sqrt in float, which adds
        // arithmetic error that can defeat a tight tolerance at large coordinates.
        double x = value.X, y = value.Y, z = value.Z;
        var length = System.Math.Sqrt((x * x) + (y * y) + (z * z));
        return MathTolerance.IsApproximatelyEqual(length, expected, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.Length(value, length, expected));
    }

    /// <summary>
    /// Asserts the vector is a unit vector (magnitude approximately <c>1</c>) within
    /// <paramref name="tolerance"/>. A failure names the length, how far it is from 1, and the components.
    /// </summary>
    [GenerateAssertion(
        ExpectationMessage = "to be a unit (normalized) vector within tolerance {tolerance}",
        InlineMethodBody = true)]
    public static AssertionResult IsNormalized(this Vector3 value, double tolerance)
    {
        // Magnitude in double precision (see HasMagnitudeApproximately): Vector3.Length()'s
        // float arithmetic adds error that can spuriously fail a tight normalization tolerance.
        double x = value.X, y = value.Y, z = value.Z;
        var length = System.Math.Sqrt((x * x) + (y * y) + (z * z));
        return MathTolerance.IsApproximatelyEqual(length, 1.0, tolerance)
            ? AssertionResult.Passed
            : AssertionResult.Failed(MathFailureMessage.Length(value, length, 1.0));
    }
}
