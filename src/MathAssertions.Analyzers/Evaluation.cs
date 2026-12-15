namespace MathAssertions.Analyzers;

/// <summary>
/// What evaluating a value of a component assertion (an expected value, the tolerance, or a part of one) can do, from
/// the most to the least; see <see cref="ValueEvaluator"/>. The single assertion of the code fix evaluates every value
/// once and before it checks any component, where the separate statements evaluate each expected value in its own
/// statement, only after the statements before it passed, and the tolerance in every statement.
/// </summary>
internal enum Evaluation
{
    /// <summary>It can change what other code reads (a call, an assignment, an <see langword="await"/>, a user-defined
    /// operator or conversion), or the analyzer does not look into it and so does not know that it cannot (a conditional
    /// <c>?:</c> or <c>??</c>, an element access, an object creation).</summary>
    HasSideEffects,

    /// <summary>It changes nothing, so it gives the same value however often and in whatever order it is evaluated, but
    /// it can throw: integer division by zero, a <see langword="checked"/> overflow, a member read on a
    /// <see langword="null"/> reference, <c>Math.Clamp</c> with its bounds the wrong way round.</summary>
    MayThrow,

    /// <summary>It changes nothing and cannot throw.</summary>
    CannotThrow,
}
