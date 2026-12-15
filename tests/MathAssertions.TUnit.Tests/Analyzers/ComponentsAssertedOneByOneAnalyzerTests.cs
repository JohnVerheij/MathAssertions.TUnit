using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MathAssertions.TUnit.Tests.Analyzers;

/// <summary>Tests for <c>ComponentsAssertedOneByOneAnalyzer</c> (<c>MATHA001</c>, info): the groups it reports and the
/// code it leaves alone.</summary>
[Category("Smoke")]
[Timeout(60_000)]
internal sealed class ComponentsAssertedOneByOneAnalyzerTests
{
    /// <summary>The types the snippets assert on, besides <c>System.Numerics</c>.</summary>
    private const string Types = """
        public sealed class Position
        {
            public double X { get; set; }
            public double Y { get; set; }
            public double Z { get; set; }
        }

        public sealed record Orientation(double X, double Y, double Z, double W);

        public struct Point
        {
            public double X, Y, Z;
        }

        public sealed class Pose
        {
            public static Pose Origin { get; } = new();
            public Vector3 Position { get; set; }
            public Position Place = new();
        }

        """;

    /// <summary>Every type with a single-assertion form is reported, in both forms, mixed, in any order of the components:
    /// <c>Vector2</c>, <c>Vector3</c>, <c>Vector4</c>, <c>Quaternion</c>, and types with <see langword="double"/>
    /// components as properties, a record and fields.</summary>
    [Test]
    public Task EveryType_BothForms_AnyOrder_AreInfo(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Groups
            {
                public async Task Test(Vector2 v2, Vector3 v3, Vector4 v4, Quaternion q, Position p, Orientation o, Point f)
                {
                    {|MATHA001:await Assert.That(v2.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v2.Y).IsEqualTo(2f).Within(1e-3f);
                    {|MATHA001:await Assert.That(v3.Z).IsApproximatelyEqualTo(3f, 1e-3f);|}
                    await Assert.That(v3.X).IsApproximatelyEqualTo(1f, 1e-3f);
                    await Assert.That(v3.Y).IsApproximatelyEqualTo(2f, 1e-3f);
                    {|MATHA001:await Assert.That(v4.W).IsEqualTo(4f).Within(1e-3f);|}
                    await Assert.That(v4.X).IsApproximatelyEqualTo(1f, 1e-3f);
                    await Assert.That(v4.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v4.Y).IsApproximatelyEqualTo(2f, 1e-3f);
                    {|MATHA001:await Assert.That(q.Y).IsEqualTo(0f).Within(1e-6f);|}
                    await Assert.That(q.W).IsEqualTo(1f).Within(1e-6f);
                    await Assert.That(q.X).IsEqualTo(0f).Within(1e-6f);
                    await Assert.That(q.Z).IsEqualTo(0f).Within(1e-6f);
                    {|MATHA001:await Assert.That(p.Y).IsEqualTo(2.0).Within(1e-9);|}
                    await Assert.That(p.X).IsApproximatelyEqualTo(1.0, 1e-9);
                    await Assert.That(p.Z).IsEqualTo(3.0).Within(1e-9);
                    {|MATHA001:await Assert.That(o.X).IsApproximatelyEqualTo(0.0, 1e-9);|}
                    await Assert.That(o.Y).IsApproximatelyEqualTo(0.0, 1e-9);
                    await Assert.That(o.Z).IsApproximatelyEqualTo(0.0, 1e-9);
                    await Assert.That(o.W).IsApproximatelyEqualTo(1.0, 1e-9);
                    {|MATHA001:await Assert.That(f.Z).IsEqualTo(3.0).Within(1e-9);|}
                    await Assert.That(f.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(f.X).IsEqualTo(1.0).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>The receivers that count as free of side effects: a local, a parameter, a field through an implicit or an
    /// explicit <see langword="this"/>, a static field, a property chain, one that starts at a static property, a
    /// <c>Nullable&lt;T&gt;.Value</c>, and a field of a type with <see langword="double"/> components.</summary>
    [Test]
    public Task SideEffectFreeReceivers_AreReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Receivers
            {
                private static Vector3 s_shared;
                private Vector3 _field;
                private readonly Pose _pose = new();

                public async Task Test(Vector3 parameter, Vector3? maybe)
                {
                    var local = parameter;
                    {|MATHA001:await Assert.That(local.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(local.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(local.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(parameter.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(parameter.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(parameter.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(_field.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(_field.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(_field.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(this._field.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(this._field.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(this._field.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(s_shared.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(s_shared.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(s_shared.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(_pose.Position.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(_pose.Position.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(_pose.Position.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(Pose.Origin.Position.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(Pose.Origin.Position.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(Pose.Origin.Position.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(maybe.Value.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(maybe.Value.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(maybe.Value.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(_pose.Place.X).IsEqualTo(1.0).Within(1e-9);|}
                    await Assert.That(_pose.Place.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(_pose.Place.Z).IsEqualTo(3.0).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>A static call of <c>IsEqualTo</c> or <c>IsApproximatelyEqualTo</c> that passes the source first reads
    /// <c>R.C</c> before the expected value and the tolerance, as the extension form and the single assertion do, so it is
    /// reported. One that passes the expected value or the tolerance before the source, by name, evaluates them before it
    /// reads <c>R.C</c>, as C# evaluates arguments in the order they are written, so it is left alone: the single assertion
    /// reads <c>R</c> first, and a read that throws (<c>maybe.Value</c> without a value) would take the place of their
    /// exception, which a <see langword="catch"/> around the statements expects.</summary>
    [Test]
    public Task StaticCall_SourceAfterAnotherArgument_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Static
            {
                public async Task ExpectedFirst(Vector3? maybe, int zero)
                {
                    try
                    {
                        await FloatEqualsAssertionExtensions.IsEqualTo(expected: 1 / zero, source: Assert.That(maybe.Value.X)).Within(1e-3f);
                        await Assert.That(maybe.Value.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(maybe.Value.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                    catch (DivideByZeroException)
                    {
                    }
                }

                public async Task ToleranceFirst(Vector3? maybe, float t)
                {
                    try
                    {
                        await ScalarAssertions.IsApproximatelyEqualTo(tolerance: Math.Clamp(t, 2f, 1f), source: Assert.That(maybe.Value.X), expected: 1f);
                        await Assert.That(maybe.Value.Y).IsApproximatelyEqualTo(2f, Math.Clamp(t, 2f, 1f));
                        await Assert.That(maybe.Value.Z).IsApproximatelyEqualTo(3f, Math.Clamp(t, 2f, 1f));
                    }
                    catch (ArgumentException)
                    {
                    }
                }

                public async Task SourceFirst(Vector3 v)
                {
                    {|MATHA001:await ScalarAssertions.IsApproximatelyEqualTo(Assert.That(v.X), 1f, 1e-3f);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, 1e-3f);
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, 1e-3f);
                    v.X = 1f;
                    {|MATHA001:await FloatEqualsAssertionExtensions.IsEqualTo(source: Assert.That(v.X), expected: 1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary><see langword="this"/> as the receiver, written out, is reported, in the tuple form for a type with
    /// <see langword="double"/> components.</summary>
    [Test]
    public Task ThisAsTheReceiver_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class Self
            {
                public double X { get; set; }
                public double Y { get; set; }
                public double Z { get; set; }

                public async Task Test()
                {
                    {|MATHA001:await Assert.That(this.X).IsEqualTo(1.0).Within(1e-9);|}
                    await Assert.That(this.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(this.Z).IsEqualTo(3.0).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>The tolerances that count: a constant, a constant expression, a parameter, a field, a <see langword="float"/>
    /// converted to the <see langword="double"/> of the overload, and a <see langword="double"/> cast to
    /// <see langword="float"/>; the other spellings of the call count too: explicit type arguments, a qualified
    /// <c>Assert</c>, and named arguments in any order.</summary>
    [Test]
    public Task TolerancesAndSpellings_AreReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Tolerances
            {
                private const float Tolerance = 1e-3f;
                private readonly float _tolerance = 1e-3f;

                public async Task Test(Vector3 v, float tolerance, Position p, double wide)
                {
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within((float)wide);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within((float)wide);
                    await Assert.That(v.Z).IsEqualTo(3f).Within((float)wide);
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(Tolerance);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(Tolerance);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(Tolerance);
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(2 * Tolerance);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(2 * Tolerance);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(2 * Tolerance);
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(tolerance);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(tolerance);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(tolerance);
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(_tolerance);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(_tolerance);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(_tolerance);
                    {|MATHA001:await Assert.That(p.X).IsApproximatelyEqualTo(1.0, tolerance);|}
                    await Assert.That(p.Y).IsApproximatelyEqualTo(2.0, tolerance);
                    await Assert.That(p.Z).IsApproximatelyEqualTo(3.0, tolerance);
                    {|MATHA001:await Assert.That<float>(v.X).IsApproximatelyEqualTo(tolerance: 1e-3f, expected: 1f);|}
                    await TUnit.Assertions.Assert.That(v.Y).IsApproximatelyEqualTo(expected: 2f, tolerance: 1e-3f);
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, tolerance: 1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A group in a nested block and in a lambda is reported; a nested block between statements ends a run.
    /// Consecutive groups on two receivers are two diagnostics, and a component asserted again starts a new run.</summary>
    [Test]
    public Task NestedBlocksAndRuns_AreReportedPerGroup(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Runs
            {
                public async Task Test(Vector3 a, Vector3 b, bool flag)
                {
                    if (flag)
                    {
                        {|MATHA001:await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(a.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    Func<Task> later = async () =>
                    {
                        {|MATHA001:await Assert.That(b.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(b.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(b.Z).IsEqualTo(3f).Within(1e-3f);
                    };
                    await later();
                    await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);
                    {
                        await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                    }
                    await Assert.That(a.Z).IsEqualTo(3f).Within(1e-3f);
                    flag = !flag;
                    {|MATHA001:await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(a.Z).IsEqualTo(3f).Within(1e-3f);
                    {|MATHA001:await Assert.That(b.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(b.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(b.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                    {|MATHA001:await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(a.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>Runs that are not a whole group are left alone: a partial group, different receivers, different
    /// tolerances, and a statement in between (a declaration, a call, an await of something else). Each case would be a
    /// group without the rule that ends it.</summary>
    [Test]
    public Task BrokenRuns_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class BrokenRuns
            {
                public async Task Test(Vector3 v, Vector3 w, Task task)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(w.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-4f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    var between = step;
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    Console.WriteLine(between);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await task;
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Task.Yield();
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A comment or a directive between two statements ends a run, as the fix would drop it, and so does a
    /// component asserted twice. A comment before the first statement or after the last does not.</summary>
    [Test]
    public Task TriviaAndRepeats_EndARun(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Trivia
            {
                public async Task Test(Vector3 v)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    // A comment the fix would drop.
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f); // a comment the fix would drop
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
            #if DEBUG
            #endif
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    step++;
                    // A comment before the group stays with it.
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f); // so does a comment after it
                }
            }
            """, cancellationToken);

    /// <summary>A receiver or a tolerance with side effects is left alone (a call, a field of a call, an indexer, an array
    /// element), and so is a source that is not made by TUnit's <c>Assert.That</c> in the statement.</summary>
    [Test]
    public Task SideEffectsAndOtherSources_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class Holder
            {
                public Vector3 Field;
            }

            public class Others
            {
                private static Vector3 Make() => Vector3.One;

                private static Holder MakeHolder() => new();

                private static float Tolerance() => 1e-3f;

                private static IAssertionSource<float> Source(float value) => Assert.That(value);

                public async Task Test(Vector3 v, List<Vector3> list, Vector3[] array)
                {
                    await Assert.That(Make().X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(Make().Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(Make().Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(MakeHolder().Field.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(MakeHolder().Field.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(MakeHolder().Field.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(Tolerance());
                    await Assert.That(v.Y).IsEqualTo(2f).Within(Tolerance());
                    await Assert.That(v.Z).IsEqualTo(3f).Within(Tolerance());
                    await Assert.That(list[0].X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(list[0].Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(list[0].Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(array[0].X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(array[0].Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(array[0].Z).IsEqualTo(3f).Within(1e-3f);
                    await That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Source(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Source(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Source(v.Z).IsEqualTo(3f).Within(1e-3f);

                    static IAssertionSource<float> That(float value) => Assert.That(value);
                }
            }
            """, cancellationToken);

    /// <summary>Other assertion chains and values are left alone: an assertion source held in a local, a <c>Within</c> on
    /// something other than <c>IsEqualTo</c>, another assertion, another type's <c>Within</c>, a static value, a member
    /// read through an implicit <see langword="this"/>, and a member that is not a component.</summary>
    [Test]
    public Task OtherChainsAndValues_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class Shape
            {
                public double Length => 0;
            }

            public struct Self
            {
                public double X, Y, Z;

                public async Task Test()
                {
                    await Assert.That(X).IsEqualTo(1.0).Within(1e-9);
                    await Assert.That(Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(Z).IsEqualTo(3.0).Within(1e-9);
                }
            }

            public class Chains
            {
                public async Task Test(Vector3 v, Shape shape, TimeSpan span)
                {
                    var source = Assert.That(v.X);
                    await source.IsEqualTo(1f).Within(1e-3f);
                    var equal = Assert.That(v.Y).IsEqualTo(2f);
                    await equal.Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1f).Within(1e-3f);
                    await Assert.That(v.X).IsGreaterThan(0f);
                    await Assert.That(v.Y).IsGreaterThan(0f);
                    await Assert.That(v.Z).IsGreaterThan(0f);
                    await Assert.That(span).IsEqualTo(span).Within(TimeSpan.Zero);
                    await Assert.That(double.Epsilon).IsEqualTo(0.0).Within(1e-9);
                    await Assert.That(shape.Length).IsEqualTo(0.0).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>Types without a single-assertion form are left alone: <see langword="float"/> components, two
    /// <see langword="double"/> components, and a <c>W</c> that is not a <see langword="double"/>; so is a scalar
    /// <c>IsApproximatelyEqualTo</c> that is not MathAssertions'.</summary>
    [Test]
    public Task TypesWithoutTheForm_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            namespace Own
            {
                public static class OwnAssertions
                {
                    public static Task<float> IsApproximatelyEqualTo(this IAssertionSource<float> source, float expected, float tolerance)
                        => Task.FromResult(expected);
                }

                public class UsesOwn
                {
                    public async Task Test(Vector3 v)
                    {
                        await Assert.That(v.X).IsApproximatelyEqualTo(1f, 1e-3f);
                        await Assert.That(v.Y).IsApproximatelyEqualTo(2f, 1e-3f);
                        await Assert.That(v.Z).IsApproximatelyEqualTo(3f, 1e-3f);
                    }
                }
            }

            public sealed record Flat(float X, float Y, float Z);

            public sealed record Planar(double X, double Y);

            public sealed record Tagged(double X, double Y, double Z, int W);

            public class Types
            {
                public async Task Test(Flat f, Planar p, Tagged t)
                {
                    await Assert.That(f.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(f.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(f.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(p.X).IsEqualTo(1.0).Within(1e-9);
                    await Assert.That(p.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(t.X).IsEqualTo(1.0).Within(1e-9);
                    await Assert.That(t.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(t.Z).IsEqualTo(3.0).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>A <c>W</c> that is static, a static property, or a method is not a component, so a type with such a
    /// <c>W</c> and <see langword="double"/> <c>X</c>, <c>Y</c> and <c>Z</c> is asserted as three components.</summary>
    [Test]
    public Task AWThatIsNotAValue_IsNotAComponent(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class StaticFieldW
            {
                public static double W;
                public double X, Y, Z;
            }

            public sealed class StaticPropertyW
            {
                public static double W { get; set; }
                public double X { get; set; }
                public double Y { get; set; }
                public double Z { get; set; }
            }

            public sealed class MethodW
            {
                public double X { get; set; }
                public double Y { get; set; }
                public double Z { get; set; }
                public double W() => 0;
            }

            public class Types
            {
                public async Task Test(StaticFieldW a, StaticPropertyW b, MethodW c)
                {
                    {|MATHA001:await Assert.That(a.X).IsEqualTo(1.0).Within(1e-9);|}
                    await Assert.That(a.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(a.Z).IsEqualTo(3.0).Within(1e-9);
                    {|MATHA001:await Assert.That(b.X).IsEqualTo(1.0).Within(1e-9);|}
                    await Assert.That(b.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(b.Z).IsEqualTo(3.0).Within(1e-9);
                    {|MATHA001:await Assert.That(c.X).IsEqualTo(1.0).Within(1e-9);|}
                    await Assert.That(c.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(c.Z).IsEqualTo(3.0).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>A group in a scope of TUnit's <c>Assert.Multiple</c> is left alone, as each assertion there reports its own
    /// failure: the body of a <see langword="using"/> statement on it, and the statements after a <see langword="using"/>
    /// declaration of it in the same or an enclosing block. A resource of another type, a method of another type named
    /// <c>Multiple</c>, and a declaration after the group do not count.</summary>
    [Test]
    public Task InAssertMultiple_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Scopes
            {
                private static System.IO.MemoryStream Scope() => new();

                public async Task Test(Vector3 v, bool flag)
                {
                    using (Assert.Multiple())
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    using (var scope = Assert.Multiple())
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    using (Scope())
                    {
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    using (Multiple())
                    {
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    {
                        var plain = 0;
                        using var other = Scope();
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                        using var collect = Assert.Multiple();
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                        if (flag)
                        {
                            await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                            await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                            await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                        }
                    }

                    static System.IO.MemoryStream Multiple() => new();
                }
            }
            """, cancellationToken);

    /// <summary>A scope of <c>Assert.Multiple</c> that a helper returns counts too, in a <see langword="using"/> statement
    /// and in a <see langword="using"/> declaration, and so does one passed to the resource. The analyzer knows such a
    /// scope by its type, the <see cref="IDisposable"/> that <c>Assert.Multiple</c> returns, so any resource of that type
    /// counts, or by the call in the resource.</summary>
    [Test]
    public Task InAssertMultipleFromAHelper_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class Holder(IDisposable scope) : IDisposable
            {
                public void Dispose() => scope.Dispose();
            }

            public class Scopes
            {
                private static IDisposable Collect() => Assert.Multiple();

                public async Task Returned(Vector3 v)
                {
                    using (Collect())
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    using (new Holder(Assert.Multiple()))
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                }

                public async Task Declared(Vector3 v)
                {
                    using var scope = Collect();
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A resource cast to the <see cref="IDisposable"/> that <c>Assert.Multiple</c> returns counts by the type
    /// written, whatever the type before the cast: a disposable of another type, and the scope itself cast through
    /// <see langword="object"/>.</summary>
    [Test]
    public Task InAssertMultipleCastToItsType_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class Resource : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public class Scopes
            {
                public async Task Cast(Vector3 v)
                {
                    using ((IDisposable)new Resource())
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }

                    using ((IDisposable)(object)Assert.Multiple())
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                }
            }
            """, cancellationToken);

    /// <summary>A scope of <c>Assert.Multiple</c> held in a variable counts in a <see langword="using"/> statement on the
    /// variable. A scope disposed by a call to <c>Dispose</c> in a <see langword="finally"/> block does not count.</summary>
    [Test]
    public Task InAssertMultipleHeldInAVariable_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Scopes
            {
                public async Task Held(Vector3 v)
                {
                    var scope = Assert.Multiple();
                    using (scope)
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                }

                public async Task DisposedByHand(Vector3 v)
                {
                    var scope = Assert.Multiple();
                    try
                    {
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                    finally
                    {
                        scope.Dispose();
                    }
                }
            }
            """, cancellationToken);

    /// <summary>Under <c>using static TUnit.Assertions.Assert;</c>, a group written with <c>That</c> is reported.</summary>
    [Test]
    public Task UsingStaticAssert_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync("""
            using System.Numerics;
            using System.Threading.Tasks;
            using TUnit.Assertions.Extensions;
            using static TUnit.Assertions.Assert;

            public class UsingStatic
            {
                public async Task Test(Vector2 v)
                {
                    {|MATHA001:await That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await That(v.Y).IsEqualTo(2f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>Generated code is left out: a group in a file marked <c>&lt;auto-generated/&gt;</c> is not reported, while
    /// the same group in a file without the mark is.</summary>
    [Test]
    public async Task GeneratedCode_IsLeftOut(CancellationToken cancellationToken)
    {
        const string body = """
            public class Generated
            {
                public async Task Test(Vector3 v)
                {
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """;

        await AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + body, cancellationToken);
        await AnalyzerHarness.VerifyAsync(
            "// <auto-generated/>\n" + AnalyzerHarness.Usings + body.Replace("{|MATHA001:", string.Empty, StringComparison.Ordinal).Replace(";|}", ";", StringComparison.Ordinal),
            cancellationToken);
    }

    /// <summary>A project without TUnit gets no diagnostic, and the analyzer registers nothing there.</summary>
    [Test]
    public Task WithoutTUnit_ReportsNothing(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync("""
            using System.Numerics;

            public class NoTUnit
            {
                public float Sum(Vector3 v)
                {
                    var x = v.X;
                    var y = v.Y;
                    return x + y + v.Z;
                }
            }
            """, AnalyzerHarness.WithoutTestLibraries, cancellationToken);

    /// <summary>The message names the receiver and the single assertion, for a <c>System.Numerics</c> type and for the
    /// tuple form; the other statements of the group are the additional locations.</summary>
    [Test]
    public async Task Message_NamesTheReceiverAndTheAssertion(CancellationToken cancellationToken)
    {
        const string body = """
                    await Assert.That(pose.Position.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(pose.Position.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(pose.Position.Z).IsApproximatelyEqualTo(3f, 1e-3f);
                    await Assert.That(pose.Place.X).IsApproximatelyEqualTo(1.0, 1e-9);
                    await Assert.That(pose.Place.Z).IsApproximatelyEqualTo(3.0, 1e-9);
                    await Assert.That(pose.Place.Y).IsApproximatelyEqualTo(2.0, 1e-9);
            """;
        var source = AnalyzerHarness.Usings + Types + "public class Messages\n{\n    public async Task Test(Pose pose)\n    {\n" + body + "\n    }\n}\n";

        var diagnostics = await AnalyzerHarness.DiagnosticsAsync(source, cancellationToken);
        var text = source.Split('\n');
        string Line(Microsoft.CodeAnalysis.Location location) => text[location.GetLineSpan().StartLinePosition.Line].Trim();

        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(static d => d.GetMessage(CultureInfo.InvariantCulture))).IsEquivalentTo(
            [
                "The components of 'pose.Position' are asserted one by one: assert the value in one statement, 'await Assert.That(pose.Position).IsApproximatelyEqualTo(new Vector3(...), 1e-3f)'",
                "The components of 'pose.Place' are asserted one by one: assert the value in one statement, 'await Assert.That((pose.Place.X, pose.Place.Y, pose.Place.Z)).IsApproximatelyEqualTo((...), 1e-9)'",
            ]);
            await Assert.That(diagnostics.Select(d => Line(d.Location))).IsEquivalentTo(
            [
                "await Assert.That(pose.Position.Y).IsEqualTo(2f).Within(1e-3f);",
                "await Assert.That(pose.Place.X).IsApproximatelyEqualTo(1.0, 1e-9);",
            ]);
            await Assert.That(diagnostics[0].AdditionalLocations.Select(Line)).IsEquivalentTo(
            [
                "await Assert.That(pose.Position.X).IsEqualTo(1f).Within(1e-3f);",
                "await Assert.That(pose.Position.Z).IsApproximatelyEqualTo(3f, 1e-3f);",
            ]);
            await Assert.That(diagnostics[1].AdditionalLocations.Select(Line)).IsEquivalentTo(
            [
                "await Assert.That(pose.Place.Z).IsApproximatelyEqualTo(3.0, 1e-9);",
                "await Assert.That(pose.Place.Y).IsApproximatelyEqualTo(2.0, 1e-9);",
            ]);
        }
    }

    /// <summary>An <c>IsEqualTo</c> of the project's own is left alone, and the analyzer does not throw on it, even when it
    /// returns TUnit's assertion, so that TUnit's <c>Within</c> follows it: one without an expected value, and one whose
    /// second parameter is not the expected value.</summary>
    [Test]
    public Task OwnIsEqualTo_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            using TUnit.Assertions.Conditions;

            public static class OwnEquals
            {
                public static FloatEqualsAssertion IsEqualTo(this IAssertionSource<float> source) => new(source.Context, 0f);

                public static FloatEqualsAssertion IsEqualTo(this IAssertionSource<float> source, string because) => new(source.Context, 0f);
            }

            public class UsesOwn
            {
                public async Task WithoutExpected(Vector3 v)
                {
                    await Assert.That(v.X).IsEqualTo().Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo().Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo().Within(1e-3f);
                }

                public async Task WithAReason(Vector3 v)
                {
                    await Assert.That(v.X).IsEqualTo("x is zero").Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo("y is zero").Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo("z is zero").Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>An expected value with side effects (a call, an <see langword="await"/>, a conversion by a user-defined
    /// operator) is left alone in any statement, in and out of the order <c>X</c>, <c>Y</c>, <c>Z</c>, <c>W</c>: the fix
    /// would evaluate it in another order, after every read of the value, and before the checks of the statements before
    /// it, whose failure its exception would replace. That takes in the last statement in that order under a constant
    /// tolerance. Expected values free of side effects in another order are reported.</summary>
    [Test]
    public Task ExpectedWithSideEffects_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public readonly struct Nominal
            {
                public static implicit operator float(Nominal nominal) => 1f;
            }

            public class Order
            {
                private static Task<float> Get(float value) => Task.FromResult(value);

                public async Task Test(Vector3 v, Queue<float> q, Nominal nominal, float y)
                {
                    await Assert.That(v.Z).IsEqualTo(q.Dequeue()).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(q.Dequeue()).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(q.Dequeue()).Within(1e-3f);
                    q.Clear();
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(await Get(2f)).Within(1e-3f);
                    q.Clear();
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(nominal).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    q.Clear();
                    await Assert.That(v.X).IsEqualTo(q.Dequeue()).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(await Get(2f)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(nominal).Within(1e-3f);
                    q.Clear();
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(nominal).Within(1e-3f);
                    q.Clear();
                    {|MATHA001:await Assert.That(v.Z).IsEqualTo(-3f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(y).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(2 * 0.5f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>One assertion reads the value before it evaluates the expected values, and the tolerance after them, so
    /// statements in the order <c>X</c>, <c>Y</c>, <c>Z</c>, <c>W</c> are left alone when an expected value could change
    /// what a later statement reads: one with side effects before the last statement, which could change a component read
    /// after it (an assignment to the value, a call that changes the object it reads) for a vector, a quaternion and
    /// <see langword="double"/> components; and one in the last statement that changes the tolerance. One in the last
    /// statement under a constant tolerance is left alone too: the fix would evaluate it before the checks of the
    /// statements before it, and <c>Dequeue</c> throws on an empty queue.</summary>
    [Test]
    public Task InOrder_ExpectedThatCanChangeALaterRead_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Reads
            {
                private static double Move(Position position)
                {
                    position.Z = 3.0;
                    return 1.0;
                }

                public async Task Test(Position place, Vector3 a, Queue<float> q)
                {
                    Vector2 v = default;
                    await Assert.That(v.X).IsApproximatelyEqualTo((v.Y = 1f) - 1f, 0f);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(1f, 0f);
                    Quaternion r = default;
                    await Assert.That(r.X).IsEqualTo(0f).Within(0f);
                    await Assert.That(r.Y).IsEqualTo(0f).Within(0f);
                    await Assert.That(r.Z).IsEqualTo((r.W = 1f) - 1f).Within(0f);
                    await Assert.That(r.W).IsEqualTo(1f).Within(0f);
                    Point p = default;
                    await Assert.That(p.X).IsEqualTo((p.Y = 2.0) - 2.0).Within(0.0);
                    await Assert.That(p.Y).IsEqualTo(2.0).Within(0.0);
                    await Assert.That(p.Z).IsEqualTo(0.0).Within(0.0);
                    place.Z = 0.0;
                    await Assert.That(place.X).IsApproximatelyEqualTo(Move(place), 1e-9);
                    await Assert.That(place.Y).IsApproximatelyEqualTo(0.0, 1e-9);
                    await Assert.That(place.Z).IsApproximatelyEqualTo(3.0, 1e-9);
                    var tolerance = 0f;
                    await Assert.That(a.X).IsEqualTo(1f).Within(tolerance);
                    await Assert.That(a.Y).IsEqualTo(2f).Within(tolerance);
                    await Assert.That(a.Z).IsEqualTo((tolerance = 1f) + 2f).Within(tolerance);
                    await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(a.Z).IsEqualTo(q.Dequeue()).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A built-in operator on values free of side effects, and a method of <c>Math</c> or <c>MathF</c> on them, is
    /// free of side effects too: as an expected value in any order of the statements, and as a tolerance. A user-defined
    /// operator, a conversion from <see langword="dynamic"/> (which can call one), a method with an <see langword="out"/>
    /// parameter, another method, and any of these on a value with side effects are not.</summary>
    [Test]
    public Task OperatorsAndMathMethods_AreFreeOfSideEffects(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public readonly struct Nominal
            {
                public static float operator -(Nominal nominal) => -1f;

                public static float operator +(Nominal nominal, float value) => value;
            }

            public class Pure
            {
                private static float Next() => 1f;

                public async Task Test(Vector3 v, Vector3 start, float angle, float tolerance, int a, int b, Nominal nominal, dynamic d)
                {
                    {|MATHA001:await Assert.That(v.Y).IsEqualTo(start.Y + 1f).Within(2 * tolerance);|}
                    await Assert.That(v.X).IsEqualTo(-start.X).Within(2 * tolerance);
                    await Assert.That(v.Z).IsEqualTo(MathF.Cos(angle) * 2f).Within(2 * tolerance);
                    {|MATHA001:await Assert.That(v.Z).IsEqualTo(Math.Max(a, b)).Within(MathF.Abs(tolerance));|}
                    await Assert.That(v.X).IsEqualTo((float)Math.Sqrt(angle)).Within(MathF.Abs(tolerance));
                    await Assert.That(v.Y).IsEqualTo(1f - MathF.Sin(angle)).Within(MathF.Abs(tolerance));
                    await Assert.That(v.Y).IsEqualTo(-nominal).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(nominal + 1f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(-Next()).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(Next() + 1f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(angle + Next()).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(MathF.Cos(Next())).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(Math.DivRem(a, b, out _)).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(Next()).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)d).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)(d + 1f)).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The single assertion evaluates every expected value before it checks a component, so an expected value that
    /// can throw after the first statement is left alone: its exception would replace the failure of an earlier
    /// assertion, and a <see langword="catch"/> around the statements would turn the failing test into a passing one.
    /// Integer division by a zero divisor, in a later statement out of the order <c>X</c>, <c>Y</c>, <c>Z</c> and in
    /// that order.</summary>
    [Test]
    public Task ExpectedThatCanThrow_AfterTheFirstStatement_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Throwing
            {
                public async Task OutOfOrder(Vector3 v, int divisor)
                {
                    try
                    {
                        await Assert.That(v.X).IsApproximatelyEqualTo(0f, 0f);
                        await Assert.That(v.Z).IsApproximatelyEqualTo(1 / divisor, 0f);
                        await Assert.That(v.Y).IsApproximatelyEqualTo(0f, 0f);
                    }
                    catch (DivideByZeroException)
                    {
                    }
                }

                public async Task InOrder(Vector3 v, int divisor)
                {
                    try
                    {
                        await Assert.That(v.X).IsApproximatelyEqualTo(0f, 0f);
                        await Assert.That(v.Y).IsApproximatelyEqualTo(1 / divisor, 0f);
                        await Assert.That(v.Z).IsApproximatelyEqualTo(0f, 0f);
                    }
                    catch (DivideByZeroException)
                    {
                    }
                }
            }
            """, cancellationToken);

    /// <summary>The operators that can throw, after the first statement: integer <c>/</c> and <c>%</c>; integer
    /// <c>+</c>, <c>-</c>, <c>*</c> and unary <c>-</c> in a <see langword="checked"/> context; and any operator on
    /// <see langword="decimal"/>, binary or unary. Each group would be reported without it.</summary>
    [Test]
    public Task OperatorsThatCanThrow_AfterTheFirstStatement_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Operators
            {
                public async Task Test(Vector3 v, int a, int b, decimal m, decimal n)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(a / b).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(a % b).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(checked(a + b)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(checked(-a)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)(m * n)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)-m).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The conversions that can throw, after the first statement: one in a <see langword="checked"/> context to
    /// an integer type, one to <see langword="decimal"/>, one from <see langword="decimal"/> to an integer type, a
    /// <c>Nullable&lt;T&gt;</c> cast to its value type, and an unboxing. Each group would be reported without it.</summary>
    [Test]
    public Task ConversionsThatCanThrow_AfterTheFirstStatement_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Conversions
            {
                public async Task Test(Vector3 v, double d, decimal m, float? maybe, object boxed)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(checked((int)d)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)(decimal)d).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((int)m).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)maybe).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)boxed).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The methods of <c>Math</c> and <c>MathF</c> that can throw, after the first statement: <c>Clamp</c>,
    /// <c>Sign</c> of a <see langword="float"/>, <c>Round</c> with digits or a <c>MidpointRounding</c>, and <c>Abs</c> of
    /// an <see langword="int"/>. An overload that does not take only <see langword="float"/> or <see langword="double"/>
    /// values counts as one that can throw, as <c>Max</c> of two <see langword="int"/> values does. Each group would be
    /// reported without it.</summary>
    [Test]
    public Task MathMethodsThatCanThrow_AfterTheFirstStatement_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Methods
            {
                public async Task Test(Vector3 v, float f, float low, float high, int i, int j)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(Math.Clamp(f, low, high)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(MathF.Sign(f)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(MathF.Round(f, 2)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(MathF.Round(f, MidpointRounding.AwayFromZero)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(Math.Abs(i)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(Math.Max(i, j)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The reads that can throw, after the first statement: a member of a reference or a <c>Nullable&lt;T&gt;</c>
    /// that the compiler's nullable analysis does not know to be not <see langword="null"/> (a nullable parameter, the
    /// <c>Value</c> of a nullable vector without a check, a nullable field); a member of a reference declared without
    /// nullable annotations, which nullable analysis takes to be not <see langword="null"/> without knowing it (a parameter
    /// where annotations are off, a field of a type declared where they are off, as in an assembly built without them);
    /// and, where nullable analysis is disabled, any member of a reference, and the <c>Value</c> of a
    /// <c>Nullable&lt;T&gt;</c> even after a check of <c>HasValue</c>. Each group would be reported without it.</summary>
    [Test]
    public Task ReadsThatCanThrow_AfterTheFirstStatement_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            #nullable disable
            public sealed class Legacy
            {
                public Pose Child = new();
            }
            #nullable restore

            public class Reads
            {
                private Pose? _maybe;

                public async Task Test(Vector3 v, Position? other, Vector3? target)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo((float)other.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(target.Value.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(_maybe.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }

            #nullable disable annotations
                public async Task Oblivious(Vector3 v, Pose pose)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(pose.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            #nullable restore

                public async Task Unannotated(Vector3 v, Legacy legacy)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(legacy.Child.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }

            #nullable disable
                public async Task Disabled(Vector3 v, Pose pose, Vector3? maybe)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(pose.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    if (maybe.HasValue)
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(maybe.Value.Y).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                }
            #nullable restore
            }
            """, cancellationToken);

    /// <summary>The expected values that cannot throw are reported after the first statement too: built-in operators on
    /// <see langword="float"/> and <see langword="double"/> values, a division and a remainder by zero included, which give
    /// infinity or NaN; integer operators other than <c>/</c> and <c>%</c> outside a <see langword="checked"/> context, and
    /// a bitwise one inside it, on <see langword="int"/> and <see langword="nint"/> values; implicit numeric conversions,
    /// explicit numeric ones to <see langword="float"/> or <see langword="double"/> (from <see langword="decimal"/> too,
    /// and in a <see langword="checked"/> context), an unchecked explicit one to an integer type, and a cast to the same
    /// type.</summary>
    [Test]
    public Task OperatorsAndConversionsThatCannotThrow_AfterTheFirstStatement_AreReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Safe
            {
                public async Task Test(Vector3 v, Position p, float f, float zero, double d, int a, int b, nint n, long big, decimal m)
                {
                    var step = 0;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Z).IsEqualTo(1f / zero).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(f % zero).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(a + b * 2 - -a).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo((~a & b | a << 2) ^ checked(a & b)).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(n * 2).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(big).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo((float)(1.0 / d)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(checked((float)d)).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo((float)m).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo((int)d).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo((float)f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(+f).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(p.X).IsEqualTo(1.0).Within(1e-9);|}
                    await Assert.That(p.Y).IsEqualTo((double)m).Within(1e-9);
                    await Assert.That(p.Z).IsEqualTo(d * d).Within(1e-9);
                }
            }
            """, cancellationToken);

    /// <summary>The <see langword="float"/> and <see langword="double"/> overloads of the methods of <c>Math</c> and
    /// <c>MathF</c> that cannot throw are reported after the first statement, every one of them, as are their arguments
    /// converted to <see langword="double"/>.</summary>
    [Test]
    public Task MathMethodsThatCannotThrow_AfterTheFirstStatement_AreReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Safe
            {
                public async Task Test(Vector3 v, float f, double d, int i)
                {
                    var step = 0;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(MathF.Abs(f) + MathF.Acos(f) + MathF.Acosh(f) + MathF.Asin(f) + MathF.Asinh(f) + MathF.Atan(f) + MathF.Atan2(f, f) + MathF.Atanh(f) + MathF.BitDecrement(f) + MathF.BitIncrement(f) + MathF.Cbrt(f) + MathF.Ceiling(f) + MathF.CopySign(f, f) + MathF.Cos(f) + MathF.Cosh(f) + MathF.Exp(f) + MathF.Floor(f) + MathF.FusedMultiplyAdd(f, f, f)).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(MathF.IEEERemainder(f, f) + MathF.ILogB(f) + MathF.Log(f) + MathF.Log(f, 2f) + MathF.Log10(f) + MathF.Log2(f) + MathF.Max(f, f) + MathF.MaxMagnitude(f, f) + MathF.Min(f, f) + MathF.MinMagnitude(f, f) + MathF.Pow(f, f) + MathF.ReciprocalEstimate(f) + MathF.ReciprocalSqrtEstimate(f) + MathF.Round(f) + MathF.Sin(f) + MathF.Sinh(f) + MathF.Sqrt(f) + MathF.Tan(f) + MathF.Tanh(f) + MathF.Truncate(f)).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo((float)(Math.Abs(d) + Math.Abs(f) + Math.Acos(d) + Math.Acosh(d) + Math.Asin(d) + Math.Asinh(d) + Math.Atan(d) + Math.Atan2(d, d) + Math.Atanh(d) + Math.BitDecrement(d) + Math.BitIncrement(d) + Math.Cbrt(d) + Math.Ceiling(d) + Math.CopySign(d, d) + Math.Cos(d) + Math.Cosh(d) + Math.Exp(d) + Math.Floor(d) + Math.FusedMultiplyAdd(d, d, d))).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo((float)(Math.IEEERemainder(d, d) + Math.ILogB(d) + Math.Log(d) + Math.Log(d, 2.0) + Math.Log10(d) + Math.Log2(d) + Math.Max(d, d) + Math.Max(f, f) + Math.MaxMagnitude(d, d) + Math.Min(d, d) + Math.Min(f, f) + Math.MinMagnitude(d, d) + Math.Pow(d, d) + Math.ReciprocalEstimate(d) + Math.ReciprocalSqrtEstimate(d) + Math.Round(d) + Math.Sin(d) + Math.Sinh(d) + Math.Sqrt(i) + Math.Tan(d) + Math.Tanh(d) + Math.Truncate(d))).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The reads that cannot throw are reported after the first statement too: a member of a value type, of
    /// <see langword="this"/> (implicit and explicit), of a static member, of a reference that nullable analysis knows to
    /// be not <see langword="null"/> before the statements (a parameter or a local declared so, one checked, or one marked
    /// with <c>!</c>, also in parentheses), and the <c>Value</c> of a <c>Nullable&lt;T&gt;</c> after a check of
    /// <c>HasValue</c>.</summary>
    [Test]
    public Task ReadsThatCannotThrow_AfterTheFirstStatement_AreReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Reads
            {
                private readonly Pose _pose = new();
                private Pose? _maybe;

                public async Task Test(Vector3 v, Vector3 target, Pose pose, Position? other, Vector3? maybe)
                {
                    var step = 0;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(target.X).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(pose.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(Pose.Origin.Position.Z).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(_pose.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(this._pose.Position.Z).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo((float)other!.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo((_maybe!).Position.Z).Within(1e-3f);
                    var copy = pose;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(copy.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    if (maybe.HasValue && other is not null)
                    {
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(v.Y).IsEqualTo(maybe.Value.Y).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo((float)other.Z).Within(1e-3f);
                    }
                }
            }
            """, cancellationToken);

    /// <summary>The first statement evaluates its expected value before any check, as the single assertion does, so that
    /// value may throw: integer division, <c>Clamp</c>, the <c>Value</c> of a <c>Nullable&lt;T&gt;</c> without a check, an
    /// operator on <see langword="decimal"/>, a <see langword="checked"/> cast to an integer type, in and out of the order
    /// <c>X</c>, <c>Y</c>, <c>Z</c>. It must still be free of side effects.</summary>
    [Test]
    public Task ExpectedThatCanThrow_InTheFirstStatement_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class First
            {
                public async Task Test(Vector3 v, int divisor, float f, Vector3? maybe, Queue<float> q, decimal m, double d)
                {
                    var step = 0;
                    {|MATHA001:await Assert.That(v.Z).IsEqualTo(1 / divisor).Within(1e-3f);|}
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(Math.Clamp(f, 0f, 1f)).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.Y).IsEqualTo(maybe.Value.Y).Within(1e-3f);|}
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo((float)(m * m)).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(checked((int)d)).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(q.Dequeue()).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>What nullable analysis knows only from a statement of the group does not count: the single assertion may
    /// evaluate a later statement's expected value before that statement's dereference. A dereference in the first
    /// statement's expected value, out of the order <c>X</c>, <c>Y</c>, <c>Z</c>, and one in the tolerance, in that order,
    /// each leave a later read of the same value alone; what a check before the statements tells counts.</summary>
    [Test]
    public Task ReadKnownOnlyFromAnEarlierStatement_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public sealed class Target
            {
                public float X, Y, Z, Tolerance;
            }

            public class Learned
            {
                public async Task InTheExpectedValue(Vector3 v, Target? target, int divisor)
                {
                    await Assert.That(v.Y).IsEqualTo(1 / divisor + target.Y).Within(1e-3f);
                    await Assert.That(v.X).IsEqualTo(target.X).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(target.Z).Within(1e-3f);
                }

                public async Task InTheTolerance(Vector3 v, Target? s, int divisor)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1 / divisor + s.Tolerance);
                    await Assert.That(v.Y).IsEqualTo(s.Y).Within(1 / divisor + s.Tolerance);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1 / divisor + s.Tolerance);
                }

                public async Task CheckedBefore(Vector3 v, Target? target, int divisor)
                {
                    if (target is null)
                    {
                        return;
                    }

                    {|MATHA001:await Assert.That(v.Y).IsEqualTo(1 / divisor + target.Y).Within(1e-3f);|}
                    await Assert.That(v.X).IsEqualTo(target.X).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(target.Z).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The rule takes the flow state of nullable analysis as given, as the README says, and the analysis takes a
    /// value of an unannotated API stored in an annotated local to be not <see langword="null"/>, so a read through the
    /// local is reported, while the same read through the unannotated field is left alone.</summary>
    [Test]
    public Task UnannotatedValueInAnAnnotatedLocal_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            #nullable disable
            public sealed class Legacy
            {
                public Pose Child;
            }
            #nullable restore

            public class Untracked
            {
                public async Task Copied(Vector3 v, Legacy legacy)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(legacy.Child.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    var child = legacy.Child;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(child.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>The rule takes the flow state of nullable analysis as given, as the README says, and the analysis does not
    /// track a captured local set to <see langword="null"/> after a lambda that reads it is created, or a field that a call
    /// sets to <see langword="null"/> after a check, so reads through them are reported. In a local function, the analysis
    /// takes a captured local as declared, so a read through a nullable one is left alone.</summary>
    [Test]
    public Task CapturedOrResetValue_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Untracked
            {
                private Pose? _pose = new();

                private void Reset() => _pose = null;

                public async Task Captured(Vector3 v)
                {
                    Pose? p = new Pose();
                    Func<Task> check = async () =>
                    {
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(v.Y).IsEqualTo(p.Position.Y).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    };
                    p = null;
                    await check();
                }

                public async Task CapturedByALocalFunction(Vector3 v)
                {
                    Pose? p = new Pose();
                    await Check();
                    p = null;
                    await Check();

                    async Task Check()
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(p.Position.Y).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                }

                public async Task ResetByACall(Vector3 v)
                {
                    if (_pose is null)
                    {
                        return;
                    }

                    Reset();
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y).IsEqualTo(_pose.Position.Y).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>C# evaluates arguments in the order they are written, so a first statement that passes the tolerance
    /// before the expected value, by name, evaluates the tolerance first, where the single assertion evaluates it last.
    /// When both can throw, the group is left alone; when only one of them can, or the expected value comes first, it is
    /// reported.</summary>
    [Test]
    public Task NamedToleranceBeforeTheExpectedValue_BothCanThrow_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Named
            {
                public async Task Test(Vector3 v, int divisor, float t, float low, float high)
                {
                    var step = 0;
                    await Assert.That(v.X).IsApproximatelyEqualTo(tolerance: Math.Clamp(t, low, high), expected: 1 / divisor);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, Math.Clamp(t, low, high));
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, Math.Clamp(t, low, high));
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(expected: 1 / divisor, tolerance: Math.Clamp(t, low, high));|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, Math.Clamp(t, low, high));
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, Math.Clamp(t, low, high));
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(tolerance: Math.Clamp(t, low, high), expected: 1f);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, Math.Clamp(t, low, high));
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, Math.Clamp(t, low, high));
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(tolerance: t, expected: 1 / divisor);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, t);
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, t);
                }
            }
            """, cancellationToken);

    /// <summary>The rule does not look into other expected values, so they are left alone even in the first statement: a
    /// conditional <c>?:</c>, a <c>??</c>, and a component of an array element.</summary>
    [Test]
    public Task ExpectedOfAnotherKind_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Others
            {
                public async Task Test(Vector3 v, bool flag, float? maybe, Vector3[] points)
                {
                    var step = 0;
                    await Assert.That(v.X).IsEqualTo(flag ? 1f : 2f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(maybe ?? 0f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    step++;
                    await Assert.That(v.X).IsEqualTo(points[0].X).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>Every statement evaluates the tolerance, the first one before any check, as the single assertion does, so
    /// a tolerance that can throw is reported: integer division, <c>Clamp</c>, the <c>Value</c> of a
    /// <c>Nullable&lt;T&gt;</c> without a check.</summary>
    [Test]
    public Task ToleranceThatCanThrow_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Tolerances
            {
                public async Task Test(Vector3 v, int divisor, float t, float? maybe)
                {
                    var step = 0;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within((float)(1 / divisor));|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within((float)(1 / divisor));
                    await Assert.That(v.Z).IsEqualTo(3f).Within((float)(1 / divisor));
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, Math.Clamp(t, 0f, 1f));|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, Math.Clamp(t, 0f, 1f));
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, Math.Clamp(t, 0f, 1f));
                    step++;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(maybe.Value);|}
                    await Assert.That(v.Y).IsEqualTo(2f).Within(maybe.Value);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(maybe.Value);
                }
            }
            """, cancellationToken);

    /// <summary>A group whose single assertion would call another <c>IsApproximatelyEqualTo</c> is left alone: one the
    /// project declares in an enclosing namespace, for a <c>Vector3</c> and for a tuple of three <see langword="double"/>
    /// values, which C# picks before this package's, so that the fix would check something else or nothing. A group of
    /// another type is reported.</summary>
    [Test]
    public Task OwnIsApproximatelyEqualToOfTheValue_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            namespace Own
            {
                public static class OwnAssertions
                {
                    public static Task IsApproximatelyEqualTo(this IAssertionSource<Vector3> source, Vector3 expected, double tolerance)
                        => Task.CompletedTask;

                    public static Task IsApproximatelyEqualTo(this IAssertionSource<(double, double, double)> source, (double, double, double) expected, double tolerance)
                        => Task.CompletedTask;
                }

                public class UsesOwn
                {
                    public async Task Test(Vector3 v, Position p, Vector2 w)
                    {
                        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                        await Assert.That(p.X).IsEqualTo(1.0).Within(1e-9);
                        await Assert.That(p.Y).IsEqualTo(2.0).Within(1e-9);
                        await Assert.That(p.Z).IsEqualTo(3.0).Within(1e-9);
                        {|MATHA001:await Assert.That(w.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(w.Y).IsEqualTo(2f).Within(1e-3f);
                    }
                }
            }
            """, cancellationToken);

    /// <summary>A group whose single assertion would call another <c>That</c> is left alone: under <c>using static</c> of
    /// TUnit's <c>Assert</c> and of a class with a <c>That</c> for a <c>Vector2</c>, the statements call TUnit's and the
    /// single assertion would call the other one, which asserts another value. A group of another type is reported.</summary>
    [Test]
    public Task OwnThatOfTheValue_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync("""
            using System.Numerics;
            using System.Threading.Tasks;
            using TUnit.Assertions.Core;
            using TUnit.Assertions.Extensions;
            using static Own.OwnAssert;
            using static TUnit.Assertions.Assert;

            namespace Own
            {
                public static class OwnAssert
                {
                    public static IAssertionSource<Vector2> That(Vector2 value) => TUnit.Assertions.Assert.That(Vector2.Zero);
                }
            }

            public class UsesOwn
            {
                public async Task Test(Vector2 v, Vector3 w)
                {
                    await That(v.X).IsEqualTo(0f).Within(1e-3f);
                    await That(v.Y).IsEqualTo(0f).Within(1e-3f);
                    {|MATHA001:await That(w.X).IsEqualTo(0f).Within(1e-3f);|}
                    await That(w.Y).IsEqualTo(0f).Within(1e-3f);
                    await That(w.Z).IsEqualTo(0f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A statement that casts the source with a cast that can throw is left alone, in both forms: the fix would
    /// drop the cast, and its exception with it. A cast to the interface the assertion is declared on cannot throw, so it
    /// is reported.</summary>
    [Test]
    public Task CastOfTheSource_ThatCanThrow_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public interface IOwnSource : IAssertionSource<float>
            {
            }

            public class Casts
            {
                public async Task Test(Vector2 v)
                {
                    await ((IOwnSource)(object)Assert.That(v.X)).IsApproximatelyEqualTo(1f, 1e-3f);
                    await ((IOwnSource)(object)Assert.That(v.Y)).IsApproximatelyEqualTo(2f, 1e-3f);
                    await ((IOwnSource)(object)Assert.That(v.X)).IsEqualTo(1f).Within(1e-3f);
                    await ((IOwnSource)(object)Assert.That(v.Y)).IsEqualTo(2f).Within(1e-3f);
                    {|MATHA001:await ((IAssertionSource<float>)Assert.That(v.X)).IsApproximatelyEqualTo(1f, 1e-3f);|}
                    await ((IAssertionSource<float>)Assert.That(v.Y)).IsEqualTo(2f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A tolerance that the statements round to <see langword="float"/> is left alone for <see langword="float"/>
    /// components: the single assertion takes it as a <see langword="double"/>, which keeps more of its digits, so it would
    /// accept another difference. That is an integer wider than 16 bits that is not a constant, and a constant
    /// <see langword="float"/> cannot hold.</summary>
    [Test]
    public Task IntegerToleranceThatFloatRounds_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Rounded
            {
                private const long Big = 16777217L;

                public async Task Test(Vector2 v, int i, uint u, long l, ulong ul, nint n, nuint nu)
                {
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, 16777217);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, 16777217);
                    await Assert.That(v.X).IsEqualTo(1f).Within(Big);
                    await Assert.That(v.Y).IsEqualTo(0f).Within(Big);
                    await Assert.That(v.X).IsEqualTo(1f).Within(i);
                    await Assert.That(v.Y).IsEqualTo(0f).Within(i);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, u);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, u);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, l);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, l);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, ul);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, ul);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, n);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, n);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, nu);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, nu);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, 2 * i);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, 2 * i);
                }
            }
            """, cancellationToken);

    /// <summary>An integer tolerance that the conversion to <see langword="float"/> keeps is reported: a constant
    /// <see langword="float"/> can hold, a value of at most 16 bits, one the statement casts to <see langword="float"/>
    /// itself (the fix keeps the cast), and any integer for <see langword="double"/> components, whose statements take it as
    /// a <see langword="double"/> too.</summary>
    [Test]
    public Task IntegerToleranceThatFloatKeeps_IsReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Kept
            {
                private const ulong Power = 1UL << 40;

                public async Task Test(Vector2 v, Position p, sbyte sb, byte b, short s, ushort us, char c, int i)
                {
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, 1);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, 1);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, 16777216);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, 16777216);
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(Power);|}
                    await Assert.That(v.Y).IsEqualTo(0f).Within(Power);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, sb);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, sb);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, b);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, b);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, s);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, s);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, us);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, us);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, c);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, c);
                    {|MATHA001:await Assert.That(v.X).IsApproximatelyEqualTo(1f, (float)i);|}
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, (float)i);
                    {|MATHA001:await Assert.That(p.X).IsApproximatelyEqualTo(1.0, i);|}
                    await Assert.That(p.Y).IsApproximatelyEqualTo(0.0, i);
                    await Assert.That(p.Z).IsApproximatelyEqualTo(0.0, i);
                }
            }
            """, cancellationToken);

    /// <summary>A project that references TUnit but not MathAssertions.TUnit gets no diagnostic: no single assertion there
    /// compiles.</summary>
    [Test]
    public Task WithoutTheAdapter_ReportsNothing(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class NoAdapter
            {
                public async Task Test(Vector3 v)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, static fileName => !fileName.StartsWith("MathAssertions", StringComparison.Ordinal), cancellationToken);

    /// <summary>A comment or a directive inside a statement of the group is left alone, as the fix would drop it, and so is
    /// a label passed explicitly as the caller-expression text of <c>Assert.That</c>, <c>IsEqualTo</c> or
    /// <c>IsApproximatelyEqualTo</c>. A statement that spans lines without either is reported.</summary>
    [Test]
    public Task CommentsInsideAndExplicitLabels_AreLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Inside
            {
                public async Task Test(Vector3 v)
                {
                    await Assert.That(v.X).IsEqualTo(1f /* nominal */).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y)
                        // the y axis
                        .IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(/* z */ 3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X).IsEqualTo(1f).Within(/* tol */ 1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y)
            #if true
                        .IsEqualTo(2f)
            #endif
                        .Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X, "x axis").IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f, "two").Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    v.X = 1f;
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, 1e-3f);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, 1e-3f);
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, 1e-3f, "three");
                    v.X = 1f;
                    {|MATHA001:await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await Assert.That(v.Y)
                        .IsEqualTo(2f)
                        .Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """, cancellationToken);

    /// <summary>A statement with a syntax error, such as a missing semicolon or a missing parenthesis, is left alone, as the
    /// IDE runs the analyzer while the code is typed.</summary>
    /// <param name="statement">The statement for <c>Y</c>, with its error.</param>
    [Test]
    [Arguments("await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f)", DisplayName = "SyntaxError_MissingSemicolon")]
    [Arguments("await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f;", DisplayName = "SyntaxError_MissingParenthesis")]
    public async Task SyntaxErrors_AreLeftAlone(string statement, CancellationToken cancellationToken)
    {
        var source = AnalyzerHarness.Usings + "public class Typing\n{\n    public async Task Test(Vector3 v)\n    {\n"
            + "        await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);\n"
            + "        " + statement + "\n"
            + "        await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);\n"
            + "    }\n}\n";

        var (errors, diagnostics) = await AnalyzerHarness.DiagnosticsOfCodeWithErrorsAsync(source, cancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(errors).IsNotEmpty();
            await Assert.That(diagnostics).IsEmpty();
        }
    }

    /// <summary>A tolerance converted by a user-defined operator, one that applies a user-defined operator, and one
    /// converted from <see langword="dynamic"/> are left alone: each operator is a call, which the fix would make once
    /// instead of once per component, and a conversion from <see langword="dynamic"/> can call one.</summary>
    [Test]
    public Task ToleranceThroughAUserDefinedOperatorOrConversion_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public readonly struct Tolerance
            {
                public static implicit operator float(Tolerance tolerance) => 1e-3f;

                public static float operator -(Tolerance tolerance) => -1e-3f;
            }

            public class Conversions
            {
                public async Task Test(Vector3 v, Tolerance tolerance, dynamic d)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(-(-tolerance));
                    await Assert.That(v.Y).IsEqualTo(2f).Within(-(-tolerance));
                    await Assert.That(v.Z).IsEqualTo(3f).Within(-(-tolerance));
                    await Assert.That(v.X).IsEqualTo(1f).Within((float)d);
                    await Assert.That(v.Y).IsEqualTo(2f).Within((float)d);
                    await Assert.That(v.Z).IsEqualTo(3f).Within((float)d);
                    await Assert.That(v.X).IsEqualTo(1f).Within(tolerance);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(tolerance);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(tolerance);
                    await Assert.That(v.X).IsApproximatelyEqualTo(1f, tolerance);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(2f, tolerance);
                    await Assert.That(v.Z).IsApproximatelyEqualTo(3f, tolerance);
                }
            }
            """, cancellationToken);

    /// <summary>A call to <c>Assert.That</c>, a receiver or a tolerance written over several lines gives a message on one
    /// line, with no white space inside the member accesses.</summary>
    [Test]
    public async Task MultiLineCalleeAndReceiver_MessageIsOneLine(CancellationToken cancellationToken)
    {
        const string body = """
                    await Assert
                        .That(pose.Position.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert
                        .That(pose.Position.Y).IsEqualTo(2f).Within(1e-3f);
                    await TUnit.Assertions
                        .Assert.That<float>(pose.Position.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(pose
                        .Place.X).IsApproximatelyEqualTo(1.0, 1e-9);
                    await Assert.That(pose
                        .Place.Y).IsApproximatelyEqualTo(2.0, 1e-9);
                    await Assert.That(pose
                        .Place.Z).IsApproximatelyEqualTo(3.0, 1e-9);
                    await Assert.That(pose.Position.X).IsApproximatelyEqualTo(1f, 2 *
                        1e-3f);
                    await Assert.That(pose.Position.Y).IsApproximatelyEqualTo(2f, 2 * 1e-3f);
                    await Assert.That(pose.Position.Z).IsApproximatelyEqualTo(3f, 2
                        * 1e-3f);
            """;
        var source = AnalyzerHarness.Usings + Types + "public class Messages\n{\n    public async Task Test(Pose pose)\n    {\n" + body + "\n    }\n}\n";

        var diagnostics = await AnalyzerHarness.DiagnosticsAsync(source, cancellationToken);

        await Assert.That(diagnostics.Select(static d => d.GetMessage(CultureInfo.InvariantCulture))).IsEquivalentTo(
        [
            "The components of 'pose.Position' are asserted one by one: assert the value in one statement, 'await Assert.That(pose.Position).IsApproximatelyEqualTo(new Vector3(...), 1e-3f)'",
            "The components of 'pose.Place' are asserted one by one: assert the value in one statement, 'await Assert.That((pose.Place.X, pose.Place.Y, pose.Place.Z)).IsApproximatelyEqualTo((...), 1e-9)'",
            "The components of 'pose.Position' are asserted one by one: assert the value in one statement, 'await Assert.That(pose.Position).IsApproximatelyEqualTo(new Vector3(...), 2 * 1e-3f)'",
        ]);
    }
}
