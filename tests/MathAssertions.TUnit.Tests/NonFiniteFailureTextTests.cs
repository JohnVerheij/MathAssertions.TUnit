using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions.Exceptions;

namespace MathAssertions.TUnit.Tests;

/// <summary>
/// Pins the failure texts of v0.7.0 for inputs whose delta is not a finite number: a NaN or infinite component, or a
/// difference past <see cref="double.MaxValue"/>, is named by its two values instead of a NaN or infinite delta, and a
/// length that is not finite reads "not" the expected one. Also pins the README's sample of a <see langword="float"/>
/// length that is not exact, and that whole-number expected values on a <see langword="double"/> tuple convert exactly.
/// </summary>
[Category("Smoke")]
[Timeout(5_000)]
internal sealed class NonFiniteFailureTextTests
{
    /// <summary>A NaN component, an infinite one and a difference past <see cref="double.MaxValue"/> each name the two
    /// values on the exceeded line; a finite one keeps its delta.</summary>
    [Test]
    public async Task ExceededLine_NamesTheValuesWhenTheDeltaIsNotFinite(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var nan = await FailureAsync(async () => await Assert.That((double.NaN, 2.0, 3.0)).IsApproximatelyEqualTo((1.0, 2.0, 4.0), 0.1));
        var infinite = await FailureAsync(async () => await Assert.That((double.PositiveInfinity, 2.0, 3.0, 4.0)).IsApproximatelyEqualTo((1.0, 2.0, 3.0, 4.0), double.PositiveInfinity));
        var overflow = await FailureAsync(async () => await Assert.That((1e308, 0.0, 0.0)).IsApproximatelyEqualTo((-1e308, 0.0, 0.0), 1.0));
        var vector = await FailureAsync(async () => await Assert.That(new Vector3(float.NaN, 0f, 0f)).IsApproximatelyEqualTo(Vector3.UnitX, 0.1));

        await Assert.That(nan).Contains("  exceeded: X (NaN vs 1), Z (1 > 0.1)", StringComparison.Ordinal);
        await Assert.That(infinite).Contains("  exceeded: X (Infinity vs 1)", StringComparison.Ordinal);
        await Assert.That(overflow).Contains("  exceeded: X (1E+308 vs -1E+308)", StringComparison.Ordinal);
        await Assert.That(vector).Contains("  exceeded: X (NaN vs 1)", StringComparison.Ordinal);
    }

    /// <summary>A length that is not finite reads "not" the expected length, with the components; a finite length keeps
    /// its distance, also for a <see langword="float"/> component that is not exact, as the README shows.</summary>
    [Test]
    public async Task LengthLine_ReadsNotWhenTheLengthIsNotFinite(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var nan = await FailureAsync(async () => await Assert.That(new Vector3(float.NaN, 0f, 0f)).IsNormalized(1e-6));
        var infinite = await FailureAsync(async () => await Assert.That(new Quaternion(float.PositiveInfinity, 0f, 0f, 0f)).IsNormalized(1e-6));
        var inexact = await FailureAsync(async () => await Assert.That(new Vector3(1.0011f, 0f, 0f)).IsNormalized(1e-6));
        var sample = await FailureAsync(async () => await Assert.That(new Vector3(1.5f, 0f, 0f)).IsNormalized(1e-6));

        await Assert.That(nan).Contains("its length was NaN, not 1 (found <NaN, 0, 0>)", StringComparison.Ordinal);
        await Assert.That(infinite).Contains("its length was Infinity, not 1 (found ", StringComparison.Ordinal);
        await Assert.That(inexact).Contains("its length was 1.001099944114685, which differs from 1 by ", StringComparison.Ordinal);
        await Assert.That(sample).Contains("its length was 1.5, which differs from 1 by 0.5 (found <1.5, 0, 0>)", StringComparison.Ordinal);
    }

    /// <summary>Whole-number expected values on a <see langword="double"/> tuple convert to <see langword="double"/>
    /// exactly: 2^24 + 1 stays apart from 2^24, which a conversion to <see langword="float"/> would merge.</summary>
    [Test]
    public async Task WholeNumberExpectedValues_ConvertToDoubleExactly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That((16_777_217.0, 0.0, 0.0)).IsApproximatelyEqualTo((16_777_217, 0, 0), 0.5);
        var apart = await FailureAsync(async () => await Assert.That((16_777_216.0, 0.0, 0.0)).IsApproximatelyEqualTo((16_777_217, 0, 0), 0.5));

        await Assert.That(apart).Contains("  exceeded: X (1 > 0.5)", StringComparison.Ordinal);
    }

    /// <summary>Runs <paramref name="assertion"/> and returns the message of the <see cref="AssertionException"/> it
    /// throws.</summary>
    /// <param name="assertion">The assertion, expected to fail.</param>
    /// <returns>The message.</returns>
    /// <exception cref="InvalidOperationException">The assertion passed.</exception>
    private static async Task<string> FailureAsync(Func<Task> assertion)
    {
        try
        {
            await assertion();
        }
        catch (AssertionException exception)
        {
            return exception.Message;
        }

        throw new InvalidOperationException("The assertion passed.");
    }
}
