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

    /// <summary>The tolerances that count: a constant, a constant expression, a parameter, a field, and a <see langword="float"/>
    /// converted to the <see langword="double"/> of the overload; the other spellings of the call count too: explicit type
    /// arguments, a qualified <c>Assert</c>, and named arguments in any order.</summary>
    [Test]
    public Task TolerancesAndSpellings_AreReported(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + Types + """
            public class Tolerances
            {
                private const float Tolerance = 1e-3f;
                private readonly float _tolerance = 1e-3f;

                public async Task Test(Vector3 v, float tolerance, Position p)
                {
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
    /// declaration of it in the same or an enclosing block. Another resource, a method of another type named
    /// <c>Multiple</c>, and a declaration after the group do not count.</summary>
    [Test]
    public Task InAssertMultiple_IsLeftAlone(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyAsync(AnalyzerHarness.Usings + """
            public class Scopes
            {
                private static IDisposable Scope() => new System.IO.MemoryStream();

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

                    static IDisposable Multiple() => new System.IO.MemoryStream();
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
}
