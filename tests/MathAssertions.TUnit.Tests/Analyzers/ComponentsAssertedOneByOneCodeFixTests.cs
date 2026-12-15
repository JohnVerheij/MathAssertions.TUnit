using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MathAssertions.Analyzers;
using MathAssertions.CodeFixes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MathAssertions.TUnit.Tests.Analyzers;

/// <summary>Tests for <see cref="ComponentsAssertedOneByOneCodeFixProvider"/>: the exact code after the fix of
/// <c>MATHA001</c>.</summary>
[Category("Smoke")]
[Timeout(60_000)]
internal sealed class ComponentsAssertedOneByOneCodeFixTests
{
    /// <summary>A namespace that declares its own <c>IsApproximatelyEqualTo</c> for a <c>Vector3</c> and for a tuple of
    /// three <see langword="double"/> values, with a group of each and a group of a <c>Vector2</c>.</summary>
    private const string OwnIsApproximatelyEqualTo = AnalyzerHarness.Usings + """
        namespace Own
        {
            public static class OwnAssertions
            {
                public static Task IsApproximatelyEqualTo(this IAssertionSource<Vector3> source, Vector3 expected, double tolerance)
                    => Task.CompletedTask;

                public static Task IsApproximatelyEqualTo(this IAssertionSource<(double, double, double)> source, (double, double, double) expected, double tolerance)
                    => Task.CompletedTask;
            }

            public sealed record Position(double X, double Y, double Z);

            public class Fix
            {
                public async Task Test(Vector3 v, Position p, Vector2 w)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(p.X).IsEqualTo(1.0).Within(1e-9);
                    await Assert.That(p.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(p.Z).IsEqualTo(3.0).Within(1e-9);
                    await Assert.That(w.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(w.Y).IsEqualTo(2f).Within(1e-3f);
                }
            }
        }
        """;

    /// <summary><see cref="OwnIsApproximatelyEqualTo"/> with the group of the <c>Vector2</c> fixed.</summary>
    private const string OwnIsApproximatelyEqualToFixed = AnalyzerHarness.Usings + """
        namespace Own
        {
            public static class OwnAssertions
            {
                public static Task IsApproximatelyEqualTo(this IAssertionSource<Vector3> source, Vector3 expected, double tolerance)
                    => Task.CompletedTask;

                public static Task IsApproximatelyEqualTo(this IAssertionSource<(double, double, double)> source, (double, double, double) expected, double tolerance)
                    => Task.CompletedTask;
            }

            public sealed record Position(double X, double Y, double Z);

            public class Fix
            {
                public async Task Test(Vector3 v, Position p, Vector2 w)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                    await Assert.That(p.X).IsEqualTo(1.0).Within(1e-9);
                    await Assert.That(p.Y).IsEqualTo(2.0).Within(1e-9);
                    await Assert.That(p.Z).IsEqualTo(3.0).Within(1e-9);
                    await Assert.That(w).IsApproximatelyEqualTo(new Vector2(1f, 2f), 1e-3f);
                }
            }
        }
        """;

    /// <summary>A <c>Vector3</c> group becomes one assertion on the vector: the expected values in component order, the
    /// tolerance as written, the comment before the first statement and the one after the last kept, the statements
    /// around the group unchanged, and the type named as the file can see it.</summary>
    [Test]
    public Task Vector3_BecomesOneAssertion(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 v)
                    {
                        var before = 1;
                        // The position after the move.
                        {|MATHA001:await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);|}
                        await Assert.That(v.X).IsApproximatelyEqualTo(1f, 1e-3f);
                        await Assert.That(v.Y).IsEqualTo(before).Within(1e-3f); // the last one
                        var after = before;
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 v)
                    {
                        var before = 1;
                        // The position after the move.
                        await Assert.That(v).IsApproximatelyEqualTo(new Vector3(1f, before, 3f), 1e-3f); // the last one
                        var after = before;
                    }
                }
                """,
            cancellationToken);

    /// <summary>An expected value that can throw stays in the fix when the first statement has it: that statement evaluates
    /// it before any check, as the single assertion does. The expected values after it cannot throw (a built-in operator,
    /// a <c>MathF</c> method), and the fix writes all of them in component order.</summary>
    [Test]
    public Task FirstExpectedThatCanThrow_StaysInTheFix(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 v, int divisor, float before, float angle)
                    {
                        {|MATHA001:await Assert.That(v.Y).IsEqualTo(1 / divisor).Within(1e-3f);|}
                        await Assert.That(v.X).IsEqualTo(before + 1f).Within(1e-3f);
                        await Assert.That(v.Z).IsEqualTo(MathF.Cos(angle)).Within(1e-3f);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 v, int divisor, float before, float angle)
                    {
                        await Assert.That(v).IsApproximatelyEqualTo(new Vector3(before + 1f, 1 / divisor, MathF.Cos(angle)), 1e-3f);
                    }
                }
                """,
            cancellationToken);

    /// <summary>The fix writes an expected value and the tolerance with the <c>checked</c> or <c>unchecked</c> around them:
    /// without it, an overflow that throws would wrap, or one that wraps would throw. Parentheses around the whole value
    /// are dropped.</summary>
    [Test]
    public Task CheckedAndUnchecked_StayInTheFix(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector2 v, int a, short b)
                    {
                        {|MATHA001:await Assert.That(v.X).IsEqualTo(checked((float)(a + 1))).Within((checked((short)(b * 2))));|}
                        await Assert.That(v.Y).IsEqualTo((unchecked((float)(a + 2)))).Within(checked((short)(b * 2)));
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector2 v, int a, short b)
                    {
                        await Assert.That(v).IsApproximatelyEqualTo(new Vector2(checked((float)(a + 1)), unchecked((float)(a + 2))), checked((short)(b * 2)));
                    }
                }
                """,
            cancellationToken);

    /// <summary>A static call that passes the source first becomes the extension form, which reads the value first as
    /// well.</summary>
    [Test]
    public Task StaticCall_BecomesTheExtensionForm(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 v)
                    {
                        {|MATHA001:await ScalarAssertions.IsApproximatelyEqualTo(Assert.That(v.X), 1f, 1e-3f);|}
                        await FloatEqualsAssertionExtensions.IsEqualTo(source: Assert.That(v.Y), expected: 2f).Within(1e-3f);
                        await Assert.That(v.Z).IsApproximatelyEqualTo(3f, 1e-3f);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 v)
                    {
                        await Assert.That(v).IsApproximatelyEqualTo(new Vector3(1f, 2f, 3f), 1e-3f);
                    }
                }
                """,
            cancellationToken);

    /// <summary>A group with an expected value that can throw after the first statement gets no fix, even for a diagnostic
    /// left from an earlier analysis: the single assertion would evaluate it before the check of the first statement, so
    /// a <see langword="catch"/> around the statements would turn their failure into a pass.</summary>
    [Test]
    public async Task LaterExpectedThatCanThrow_GetsNoFix(CancellationToken cancellationToken)
    {
        using var workspace = new AdhocWorkspace();
        var document = AnalyzerHarness.CreateDocument(workspace, AnalyzerHarness.Usings + """
            public class Fix
            {
                public async Task Test(Vector3 v, int divisor)
                {
                    await Assert.That(v.X).IsApproximatelyEqualTo(0f, 0f);
                    await Assert.That(v.Z).IsApproximatelyEqualTo(1 / divisor, 0f);
                    await Assert.That(v.Y).IsApproximatelyEqualTo(0f, 0f);
                }
            }
            """);
        var statements = Statements((await document.GetSyntaxRootAsync(cancellationToken))!);

        var actions = await AnalyzerHarness.CodeFixesAsync(document, Stale(statements[0]), cancellationToken);

        await Assert.That(actions).IsEmpty();
    }

    /// <summary>A call to <c>Assert.That</c> or a receiver written over several lines becomes one line, with no white space
    /// inside the member accesses.</summary>
    [Test]
    public Task MultiLineCalleeAndReceiver_BecomeOneLine(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public sealed record Pose(Vector3 Position);

                public class Fix
                {
                    public async Task Test(Pose pose)
                    {
                        {|MATHA001:await Assert
                            .That(pose
                                .Position.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert
                            .That(pose.Position.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(pose.Position.Z).IsEqualTo(3f).Within(1e-3f);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public sealed record Pose(Vector3 Position);

                public class Fix
                {
                    public async Task Test(Pose pose)
                    {
                        await Assert.That(pose.Position).IsApproximatelyEqualTo(new Vector3(1f, 2f, 3f), 1e-3f);
                    }
                }
                """,
            cancellationToken);

    /// <summary>A <c>Quaternion</c> group becomes one assertion with the components in the order X, Y, Z, W.</summary>
    [Test]
    public Task Quaternion_BecomesOneAssertion(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Quaternion q)
                    {
                        {|MATHA001:await Assert.That(q.W).IsEqualTo(1f).Within(1e-6f);|}
                        await Assert.That(q.X).IsEqualTo(0f).Within(1e-6f);
                        await Assert.That(q.Y).IsEqualTo(0f).Within(1e-6f);
                        await Assert.That(q.Z).IsEqualTo(0f).Within(1e-6f);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Quaternion q)
                    {
                        await Assert.That(q).IsApproximatelyEqualTo(new Quaternion(0f, 0f, 0f, 1f), 1e-6f);
                    }
                }
                """,
            cancellationToken);

    /// <summary>A type with <see langword="double"/> components becomes one assertion on the tuple of its components,
    /// with three and with four components.</summary>
    [Test]
    public Task DoubleComponents_BecomeOneTupleAssertion(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public sealed class Position
                {
                    public double X { get; set; }
                    public double Y { get; set; }
                    public double Z { get; set; }
                }

                public sealed record Orientation(double X, double Y, double Z, double W);

                public sealed record Pose(Position Position, Orientation Orientation);

                public class Fix
                {
                    public async Task Test(Pose pose)
                    {
                        {|MATHA001:await Assert.That(pose.Position.X).IsEqualTo(1.0).Within(1e-9);|}
                        await Assert.That(pose.Position.Y).IsEqualTo(2.0).Within(1e-9);
                        await Assert.That(pose.Position.Z).IsApproximatelyEqualTo(3.0, 1e-9);
                        {|MATHA001:await Assert.That(pose.Orientation.W).IsApproximatelyEqualTo(1, 1e-9);|}
                        await Assert.That(pose.Orientation.Z).IsApproximatelyEqualTo(0, 1e-9);
                        await Assert.That(pose.Orientation.Y).IsApproximatelyEqualTo(0, 1e-9);
                        await Assert.That(pose.Orientation.X).IsApproximatelyEqualTo(0, 1e-9);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public sealed class Position
                {
                    public double X { get; set; }
                    public double Y { get; set; }
                    public double Z { get; set; }
                }

                public sealed record Orientation(double X, double Y, double Z, double W);

                public sealed record Pose(Position Position, Orientation Orientation);

                public class Fix
                {
                    public async Task Test(Pose pose)
                    {
                        await Assert.That((pose.Position.X, pose.Position.Y, pose.Position.Z)).IsApproximatelyEqualTo((1.0, 2.0, 3.0), 1e-9);
                        await Assert.That((pose.Orientation.X, pose.Orientation.Y, pose.Orientation.Z, pose.Orientation.W)).IsApproximatelyEqualTo((0, 0, 0, 1), 1e-9);
                    }
                }
                """,
            cancellationToken);

    /// <summary><c>Vector2</c> and <c>Vector4</c> groups become one assertion each; named arguments in any order give the
    /// expected value and the tolerance their places.</summary>
    [Test]
    public Task Vector2AndVector4_BecomeOneAssertionEach(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector2 a, Vector4 b)
                    {
                        {|MATHA001:await Assert.That(a.Y).IsApproximatelyEqualTo(tolerance: 1e-3f, expected: 2f);|}
                        await Assert.That(a.X).IsApproximatelyEqualTo(expected: 1f, tolerance: 1e-3f);
                        {|MATHA001:await Assert.That(b.X).IsEqualTo(1f).Within(1e-3f);|}
                        await Assert.That(b.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(b.Z).IsEqualTo(3f).Within(1e-3f);
                        await Assert.That(b.W).IsEqualTo(4f).Within(1e-3f);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector2 a, Vector4 b)
                    {
                        await Assert.That(a).IsApproximatelyEqualTo(new Vector2(1f, 2f), 1e-3f);
                        await Assert.That(b).IsApproximatelyEqualTo(new Vector4(1f, 2f, 3f, 4f), 1e-3f);
                    }
                }
                """,
            cancellationToken);

    /// <summary>Without <c>using System.Numerics;</c>, the type keeps its namespace; the call keeps the spelling of the
    /// first statement's <c>Assert.That</c>, without its type arguments.</summary>
    [Test]
    public Task WithoutTheNamespaceImported_TheTypeIsQualified(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            """
            using System.Threading.Tasks;
            using TUnit.Assertions.Extensions;

            public class Fix
            {
                public async Task Test(System.Numerics.Vector3 v)
                {
                    {|MATHA001:await TUnit.Assertions.Assert.That<float>(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await TUnit.Assertions.Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await TUnit.Assertions.Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """,
            """
            using System.Threading.Tasks;
            using TUnit.Assertions.Extensions;

            public class Fix
            {
                public async Task Test(System.Numerics.Vector3 v)
                {
                    await TUnit.Assertions.Assert.That(v).IsApproximatelyEqualTo(new System.Numerics.Vector3(1f, 2f, 3f), 1e-3f);
                }
            }
            """,
            cancellationToken);

    /// <summary>Under <c>using static TUnit.Assertions.Assert;</c>, the single assertion calls <c>That</c> too.</summary>
    [Test]
    public Task UsingStaticAssert_KeepsThat(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAsync(
            """
            using System.Numerics;
            using System.Threading.Tasks;
            using TUnit.Assertions.Extensions;
            using static TUnit.Assertions.Assert;

            public class Fix
            {
                public async Task Test(Vector3 v)
                {
                    {|MATHA001:await That<float>(v.X).IsEqualTo(1f).Within(1e-3f);|}
                    await That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """,
            """
            using System.Numerics;
            using System.Threading.Tasks;
            using TUnit.Assertions.Extensions;
            using static TUnit.Assertions.Assert;

            public class Fix
            {
                public async Task Test(Vector3 v)
                {
                    await That(v).IsApproximatelyEqualTo(new Vector3(1f, 2f, 3f), 1e-3f);
                }
            }
            """,
            cancellationToken);

    /// <summary>Fix all replaces every group of the document in one change, two groups of one block included.</summary>
    [Test]
    public Task FixAll_ReplacesEveryGroup(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAllAsync(
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 a, Vector3 b, Quaternion q)
                    {
                        await Assert.That(a.X).IsEqualTo(1f).Within(1e-3f);
                        await Assert.That(a.Y).IsEqualTo(2f).Within(1e-3f);
                        await Assert.That(a.Z).IsEqualTo(3f).Within(1e-3f);
                        await Assert.That(b.X).IsEqualTo(4f).Within(1e-3f);
                        await Assert.That(b.Y).IsEqualTo(5f).Within(1e-3f);
                        await Assert.That(b.Z).IsEqualTo(6f).Within(1e-3f);
                    }

                    public async Task Other(Quaternion q)
                    {
                        await Assert.That(q.X).IsEqualTo(0f).Within(1e-6f);
                        await Assert.That(q.Y).IsEqualTo(0f).Within(1e-6f);
                        await Assert.That(q.Z).IsEqualTo(0f).Within(1e-6f);
                        await Assert.That(q.W).IsEqualTo(1f).Within(1e-6f);
                    }
                }
                """,
            AnalyzerHarness.Usings + """
                public class Fix
                {
                    public async Task Test(Vector3 a, Vector3 b, Quaternion q)
                    {
                        await Assert.That(a).IsApproximatelyEqualTo(new Vector3(1f, 2f, 3f), 1e-3f);
                        await Assert.That(b).IsApproximatelyEqualTo(new Vector3(4f, 5f, 6f), 1e-3f);
                    }

                    public async Task Other(Quaternion q)
                    {
                        await Assert.That(q).IsApproximatelyEqualTo(new Quaternion(0f, 0f, 0f, 1f), 1e-6f);
                    }
                }
                """,
            cancellationToken);

    /// <summary>A group whose single assertion would call an <c>IsApproximatelyEqualTo</c> that the project declares in an
    /// enclosing namespace gets no fix, even for a diagnostic left from an earlier analysis: C# would pick that method
    /// before this package's, and it could check something else or nothing. A group of another type in the same namespace
    /// gets its fix.</summary>
    [Test]
    public async Task OwnIsApproximatelyEqualTo_GetsNoFix(CancellationToken cancellationToken)
    {
        using var workspace = new AdhocWorkspace();
        var document = AnalyzerHarness.CreateDocument(workspace, OwnIsApproximatelyEqualTo);
        var statements = Statements((await document.GetSyntaxRootAsync(cancellationToken))!);

        var onVector3 = await AnalyzerHarness.CodeFixesAsync(document, Stale(statements[0]), cancellationToken);
        var onTuple = await AnalyzerHarness.CodeFixesAsync(document, Stale(statements[3]), cancellationToken);
        var onVector2 = await AnalyzerHarness.CodeFixesAsync(document, Stale(statements[6]), cancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(onVector3).IsEmpty();
            await Assert.That(onTuple).IsEmpty();
            await Assert.That(onVector2.Select(static action => action.Title)).IsEquivalentTo(["Assert 'w' in one IsApproximatelyEqualTo"]);
        }
    }

    /// <summary>Fix all checks each group too: given a diagnostic left from an earlier analysis on a group whose single
    /// assertion would call the project's own <c>IsApproximatelyEqualTo</c>, it leaves that group as written and fixes the
    /// others.</summary>
    [Test]
    public Task FixAll_LeavesAGroupWhoseAssertionCallsAnotherMethod(CancellationToken cancellationToken)
        => AnalyzerHarness.VerifyFixAllAsync(
            OwnIsApproximatelyEqualTo,
            OwnIsApproximatelyEqualToFixed,
            static root => [Statements(root)[0], Statements(root)[3]],
            cancellationToken);

    /// <summary>A diagnostic the code no longer matches gets no fix: one on a member instead of a statement of a block, and
    /// one on a statement that does not start a group.</summary>
    [Test]
    public async Task StaleDiagnostic_GetsNoFix(CancellationToken cancellationToken)
    {
        using var workspace = new AdhocWorkspace();
        var document = AnalyzerHarness.CreateDocument(workspace, AnalyzerHarness.Usings + """
            public class Fix
            {
                public async Task Test(Vector3 v)
                {
                    await Assert.That(v.X).IsEqualTo(1f).Within(1e-3f);
                    await Assert.That(v.Y).IsEqualTo(2f).Within(1e-3f);
                    await Assert.That(v.Z).IsEqualTo(3f).Within(1e-3f);
                }
            }
            """);
        var root = (await document.GetSyntaxRootAsync(cancellationToken))!;
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
        var second = method.Body!.Statements[1];

        var onMember = await AnalyzerHarness.CodeFixesAsync(document, Stale(method), cancellationToken);
        var onSecond = await AnalyzerHarness.CodeFixesAsync(document, Stale(second), cancellationToken);
        var onFirst = await AnalyzerHarness.CodeFixesAsync(document, Stale(method.Body.Statements[0]), cancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(onMember).IsEmpty();
            await Assert.That(onSecond).IsEmpty();
            await Assert.That(onFirst.Select(static action => action.Title)).IsEquivalentTo(["Assert 'v' in one IsApproximatelyEqualTo"]);
        }
    }

    /// <summary>The provider fixes <c>MATHA001</c>, and fixes all of a scope in one batch.</summary>
    [Test]
    public async Task Provider_FixesTheRuleInBatches(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var provider = new ComponentsAssertedOneByOneCodeFixProvider();

        using (Assert.Multiple())
        {
            await Assert.That(provider.FixableDiagnosticIds).IsEquivalentTo(["MATHA001"]);
            await Assert.That(provider.GetFixAllProvider()).IsSameReferenceAs(WellKnownFixAllProviders.BatchFixer);
        }
    }

    /// <summary>Creates a diagnostic of the rule at a node, as one left from an earlier version of the code.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The diagnostic.</returns>
    private static Diagnostic Stale(SyntaxNode node)
        => Diagnostic.Create(MathDiagnostics.ComponentsAssertedOneByOne, node.GetLocation(), "v", "...");

    /// <summary>Gets the statements of the method with a block body, the test method of a snippet.</summary>
    /// <param name="root">The root of the snippet.</param>
    /// <returns>The statements.</returns>
    private static SyntaxList<StatementSyntax> Statements(SyntaxNode root)
        => root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(static method => method.Body is not null).Body!.Statements;
}
