using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MathAssertions.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MathAssertions.TUnit.Tests.Analyzers;

/// <summary>Tests of the descriptor, its help link into the README, and the analyzer's defensive paths.</summary>
[Category("Smoke")]
[Timeout(30_000)]
internal sealed class MathDiagnosticsTests
{
    /// <summary>The rule: ID, severity, enabled by default, category, and a help link to the rule's README section.</summary>
    [Test]
    public async Task Descriptor_HasTheDesignedSeverityAndHelpLink(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var descriptors = new ComponentsAssertedOneByOneAnalyzer().SupportedDiagnostics;

        await Assert.That(descriptors.Select(static d => $"{d.Id} {d.DefaultSeverity} {d.IsEnabledByDefault} {d.Category} {d.HelpLinkUri}")).IsEquivalentTo(
        [
            "MATHA001 Info True MathAssertions https://mathassertions.dev/#matha001",
        ]);
    }

    /// <summary>The README has a section heading for every rule, the anchor its help link points to.</summary>
    [Test]
    public async Task Readme_HasASectionForEveryRule(CancellationToken cancellationToken)
    {
        var readme = await File.ReadAllLinesAsync(Path.Combine(RepositoryRoot(), "README.md"), cancellationToken);
        var headings = readme.Where(static line => line.StartsWith("### MATHA", StringComparison.Ordinal)).Select(static line => line[4..]).ToList();

        await Assert.That(headings).IsEquivalentTo(new ComponentsAssertedOneByOneAnalyzer().SupportedDiagnostics.Select(static d => d.Id));
    }

    /// <summary>The analyzer rejects a null context.</summary>
    [Test]
    public async Task Initialize_NullContext_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var analyzer = new ComponentsAssertedOneByOneAnalyzer();

        await Assert.That(() => analyzer.Initialize(null!)).ThrowsExactly<ArgumentNullException>();
    }

    /// <summary>A compilation without references resolves no symbol, and no type has a <c>System.Numerics</c> form.</summary>
    [Test]
    public async Task MathSymbols_EmptyCompilation_ResolvesNothing(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var symbols = MathSymbols.Create(CSharpCompilation.Create("Empty"));

        using (Assert.Multiple())
        {
            await Assert.That(symbols.Assert).IsNull();
            await Assert.That(symbols.AssertionsAssembly).IsNull();
            await Assert.That(symbols.ToleranceBasedEquals).IsNull();
            await Assert.That(symbols.ScalarAssertions).IsNull();
            await Assert.That(symbols.Adapter).IsNull();
            await Assert.That(symbols.SystemMath).IsNull();
            await Assert.That(symbols.SystemMathF).IsNull();
            await Assert.That(symbols.MultipleScope).IsNull();
            await Assert.That(symbols.Vector2).IsNull();
            await Assert.That(symbols.Vector3).IsNull();
            await Assert.That(symbols.Vector4).IsNull();
            await Assert.That(symbols.Quaternion).IsNull();
            await Assert.That(symbols.NumericsComponents(null)).IsNull();
        }
    }

    /// <summary>The type of an <c>Assert.Multiple</c> scope is the type TUnit's <c>Assert.Multiple</c> returns, and
    /// <see langword="null"/> for an <c>Assert</c> without <c>Multiple</c>.</summary>
    [Test]
    public async Task MathSymbols_MultipleScope_IsTheReturnTypeOfMultiple(CancellationToken cancellationToken)
    {
        using var workspace = new AdhocWorkspace();
        var tunit = (await AnalyzerHarness.CreateDocument(workspace, "public static class C { }").Project.GetCompilationAsync(cancellationToken))!;
        var own = CSharpCompilation.Create(
            "OwnAssert",
            [CSharpSyntaxTree.ParseText("namespace TUnit.Assertions { public static class Assert { } }", cancellationToken: cancellationToken)],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using (Assert.Multiple())
        {
            await Assert.That(MathSymbols.Create(tunit).MultipleScope?.ToDisplayString()).IsEqualTo("System.IDisposable");
            await Assert.That(MathSymbols.Create(own).Assert).IsNotNull();
            await Assert.That(MathSymbols.Create(own).MultipleScope).IsNull();
        }
    }

    /// <summary><c>MathSymbols.Argument</c> gives the value passed to a parameter, and <see langword="null"/> for an ordinal
    /// the method does not have, instead of throwing.</summary>
    [Test]
    public async Task MathSymbols_Argument_OutOfRange_IsNull(CancellationToken cancellationToken)
    {
        var invocation = await InvocationAsync(cancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(MathSymbols.Argument(invocation, 0)?.ConstantValue.Value).IsEqualTo(1);
            await Assert.That(MathSymbols.Argument(invocation, 1)).IsNull();
            await Assert.That(MathSymbols.Argument(invocation, -1)).IsNull();
        }
    }

    /// <summary><c>ComponentAssertion.Values</c> gathers the three values of an assertion form only when the call passes each
    /// of them.</summary>
    [Test]
    public async Task ComponentAssertion_Values_MissingOne_IsNull(CancellationToken cancellationToken)
    {
        var value = await InvocationAsync(cancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(ComponentAssertion.Values(value, value, value)).IsNotNull();
            await Assert.That(ComponentAssertion.Values(null, value, value)).IsNull();
            await Assert.That(ComponentAssertion.Values(value, null, value)).IsNull();
            await Assert.That(ComponentAssertion.Values(value, value, null)).IsNull();
        }
    }

    /// <summary>An operation without a type, which Roslyn allows, has no special type and is not taken for a value type
    /// that cannot be <see langword="null"/>, so the analyzer counts it as one that can throw instead of failing on
    /// it.</summary>
    [Test]
    public async Task TypeHelpers_NoType_IsNeitherANumberNorAValueType(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using (Assert.Multiple())
        {
            await Assert.That(MathSymbols.SpecialTypeOf(null)).IsEqualTo(SpecialType.None);
            await Assert.That(ValueEvaluator.IsNonNullableValueType(null)).IsFalse();
        }
    }

    /// <summary>An operation that reads no local, parameter, field or property has no declared nullable annotation, as a
    /// declaration without annotations has none, so nullable analysis is not trusted for it.</summary>
    [Test]
    public async Task DeclaredAnnotation_OfAnotherOperation_IsNone(CancellationToken cancellationToken)
    {
        var invocation = await InvocationAsync(cancellationToken);

        await Assert.That(ValueEvaluator.DeclaredAnnotation(invocation)).IsEqualTo(NullableAnnotation.None);
    }

    /// <summary>The analyzer runs on a compilation without references and reports nothing.</summary>
    [Test]
    public async Task Analyzer_OnACompilationWithoutReferences_ReportsNothing(CancellationToken cancellationToken)
    {
        var compilation = CSharpCompilation.Create(
            "Empty",
            [CSharpSyntaxTree.ParseText("class C { void M() { } }", cancellationToken: cancellationToken)],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diagnostics = await compilation.WithAnalyzers([new ComponentsAssertedOneByOneAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);

        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>Compiles a method that calls itself with one argument and returns the call.</summary>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The invocation <c>M(1)</c> of <c>M(int a)</c>.</returns>
    private static async Task<IInvocationOperation> InvocationAsync(CancellationToken cancellationToken)
    {
        using var workspace = new AdhocWorkspace();
        var document = AnalyzerHarness.CreateDocument(workspace, "public static class C\n{\n    public static int M(int a) => M(1);\n}\n");
        var model = (await document.GetSemanticModelAsync(cancellationToken))!;
        var call = (await document.GetSyntaxRootAsync(cancellationToken))!.DescendantNodes().OfType<InvocationExpressionSyntax>().Single();
        return (IInvocationOperation)model.GetOperation(call, cancellationToken)!;
    }

    /// <summary>Finds the repository root: the folder of the solution file, above the test's output folder.</summary>
    /// <returns>The repository root.</returns>
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory.GetFiles("MathAssertions.TUnit.slnx").Length is 0)
        {
            directory = directory.Parent ?? throw new InvalidOperationException("No MathAssertions.TUnit.slnx above " + AppContext.BaseDirectory);
        }

        return directory.FullName;
    }
}
