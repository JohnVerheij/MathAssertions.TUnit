using System;
using System.Numerics;
using System.Threading.Tasks;

namespace MathAssertions.Tests;

/// <summary>
/// Tests for the component-tuple overloads of <see cref="MathTolerance.IsApproximatelyEqual(double, double, double)"/>
/// (v0.7.0). An exact-reference grid: every pair of edge values (zero, negative zero, tiny, the tolerance boundaries,
/// huge, NaN, both infinities), in every component position and under every tolerance, must give the same verdict as the
/// reference: the scalar comparison for a <see langword="double"/> tuple, and the <see cref="Vector3"/> /
/// <see cref="Vector4"/> overload for a <see langword="float"/> tuple, whose components widen the same way. Plus the
/// precision a float projection loses, and the tolerance guard.
/// </summary>
[Category("Smoke")]
internal sealed class TupleToleranceTests
{
    private static readonly double[] Values =
    [
        0.0, -0.0, 1e-12, -1e-12, double.Epsilon, 0.1, 0.2, 1.0, 1.1, 1.0000000001, 2.0, 1e300, -1e300,
        double.NaN, double.PositiveInfinity, double.NegativeInfinity,
    ];

    private static readonly float[] FloatValues =
    [
        0f, -0f, 1e-7f, float.Epsilon, 0.1f, 0.2f, 1f, 1.1f, 1.0000001f, 2f, 3e38f, -3e38f,
        float.NaN, float.PositiveInfinity, float.NegativeInfinity,
    ];

    private static readonly double[] Tolerances = [0.0, 1e-12, 0.1, 1.0, double.PositiveInfinity];

    [Test]
    public async Task DoubleTuples_AgreeWithTheScalarComparison_InEveryPosition()
    {
        var checkedPairs = 0;
        var mismatches = 0;
        foreach (var tolerance in Tolerances)
        {
            foreach (var a in Values)
            {
                foreach (var b in Values)
                {
                    var reference = MathTolerance.IsApproximatelyEqual(a, b, tolerance);
                    bool[] verdicts =
                    [
                        MathTolerance.IsApproximatelyEqual((a, 2.0, 3.0), (b, 2.0, 3.0), tolerance),
                        MathTolerance.IsApproximatelyEqual((1.0, a, 3.0), (1.0, b, 3.0), tolerance),
                        MathTolerance.IsApproximatelyEqual((1.0, 2.0, a), (1.0, 2.0, b), tolerance),
                        MathTolerance.IsApproximatelyEqual((a, 2.0, 3.0, 4.0), (b, 2.0, 3.0, 4.0), tolerance),
                        MathTolerance.IsApproximatelyEqual((1.0, a, 3.0, 4.0), (1.0, b, 3.0, 4.0), tolerance),
                        MathTolerance.IsApproximatelyEqual((1.0, 2.0, a, 4.0), (1.0, 2.0, b, 4.0), tolerance),
                        MathTolerance.IsApproximatelyEqual((1.0, 2.0, 3.0, a), (1.0, 2.0, 3.0, b), tolerance),
                        MathTolerance.IsApproximatelyEqual((a, a, a), (b, b, b), tolerance),
                        MathTolerance.IsApproximatelyEqual((a, a, a, a), (b, b, b, b), tolerance),
                    ];
                    mismatches += Array.FindAll(verdicts, verdict => verdict != reference).Length;
                    checkedPairs++;
                }
            }
        }

        await Assert.That(checkedPairs).IsEqualTo(Tolerances.Length * Values.Length * Values.Length);
        await Assert.That(mismatches).IsEqualTo(0);
    }

    [Test]
    public async Task FloatTuples_AgreeWithTheVectorOverloads_InEveryPosition()
    {
        var checkedPairs = 0;
        var mismatches = 0;
        foreach (var tolerance in Tolerances)
        {
            foreach (var a in FloatValues)
            {
                foreach (var b in FloatValues)
                {
                    // A float tuple converts to the double overload, widening each component as a Vector3 does.
                    bool[] pairs =
                    [
                        MathTolerance.IsApproximatelyEqual((a, 2f, 3f), (b, 2f, 3f), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector3(a, 2f, 3f), new Vector3(b, 2f, 3f), tolerance),
                        MathTolerance.IsApproximatelyEqual((1f, a, 3f), (1f, b, 3f), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector3(1f, a, 3f), new Vector3(1f, b, 3f), tolerance),
                        MathTolerance.IsApproximatelyEqual((1f, 2f, a), (1f, 2f, b), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector3(1f, 2f, a), new Vector3(1f, 2f, b), tolerance),
                        MathTolerance.IsApproximatelyEqual((a, 2f, 3f, 4f), (b, 2f, 3f, 4f), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector4(a, 2f, 3f, 4f), new Vector4(b, 2f, 3f, 4f), tolerance),
                        MathTolerance.IsApproximatelyEqual((1f, a, 3f, 4f), (1f, b, 3f, 4f), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector4(1f, a, 3f, 4f), new Vector4(1f, b, 3f, 4f), tolerance),
                        MathTolerance.IsApproximatelyEqual((1f, 2f, a, 4f), (1f, 2f, b, 4f), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector4(1f, 2f, a, 4f), new Vector4(1f, 2f, b, 4f), tolerance),
                        MathTolerance.IsApproximatelyEqual((1f, 2f, 3f, a), (1f, 2f, 3f, b), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector4(1f, 2f, 3f, a), new Vector4(1f, 2f, 3f, b), tolerance),
                        MathTolerance.IsApproximatelyEqual((a, a, a), (b, b, b), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector3(a), new Vector3(b), tolerance),
                        MathTolerance.IsApproximatelyEqual((a, a, a, a), (b, b, b, b), tolerance)
                            == MathTolerance.IsApproximatelyEqual(new Vector4(a), new Vector4(b), tolerance),
                    ];
                    mismatches += Array.FindAll(pairs, same => !same).Length;
                    checkedPairs++;
                }
            }
        }

        await Assert.That(checkedPairs).IsEqualTo(Tolerances.Length * FloatValues.Length * FloatValues.Length);
        await Assert.That(mismatches).IsEqualTo(0);
    }

    [Test]
    public async Task IntegerTuples_AreComparedInDouble_NotRoundedToFloat()
    {
        // 2^24 + 1 is the first integer a float cannot hold: with a float overload, both tuples would round to 2^24.
        const int Above = 16_777_217;
        const long AboveLong = 16_777_217L;

        await Assert.That(MathTolerance.IsApproximatelyEqual((Above, 0, 0), (16_777_216, 0, 0), 0.5)).IsFalse();
        await Assert.That(MathTolerance.IsApproximatelyEqual((Above, 0, 0, 0), (16_777_216, 0, 0, 0), 0.5)).IsFalse();
        await Assert.That(MathTolerance.IsApproximatelyEqual((AboveLong, 0L, 0L), (16_777_216L, 0L, 0L), 0.5)).IsFalse();
        await Assert.That(MathTolerance.IsApproximatelyEqual((Above, 0, 0), (16_777_217, 0, 0), 0.5)).IsTrue();
    }

    [Test]
    public async Task DoubleTuples_KeepThePrecisionAFloatVectorLoses()
    {
        (double X, double Y, double Z) actual = (1.0000000001, 0.0, 0.0);
        (double X, double Y, double Z) expected = (1.0, 0.0, 0.0);

        await Assert.That(MathTolerance.IsApproximatelyEqual(actual, expected, 1e-11)).IsFalse();
        await Assert.That(MathTolerance.IsApproximatelyEqual(new Vector3(1.0000000001f, 0f, 0f), Vector3.UnitX, 1e-11)).IsTrue();
    }

    [Test]
    [Arguments(-1.0)]
    [Arguments(double.NaN)]
    public async Task ATolerance_ThatIsNegativeOrNaN_Throws(double tolerance)
    {
        await Assert.That(() => MathTolerance.IsApproximatelyEqual((1.0, 2.0, 3.0), (1.0, 2.0, 3.0), tolerance)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => MathTolerance.IsApproximatelyEqual((1.0, 2.0, 3.0, 4.0), (1.0, 2.0, 3.0, 4.0), tolerance)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => MathTolerance.IsApproximatelyEqual((1f, 2f, 3f), (1f, 2f, 3f), tolerance)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => MathTolerance.IsApproximatelyEqual((1f, 2f, 3f, 4f), (1f, 2f, 3f, 4f), tolerance)).Throws<ArgumentOutOfRangeException>();
    }
}
