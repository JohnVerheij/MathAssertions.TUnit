using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MathAssertions.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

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
            await Assert.That(symbols.ToleranceBasedEquals).IsNull();
            await Assert.That(symbols.ScalarAssertions).IsNull();
            await Assert.That(symbols.Vector2).IsNull();
            await Assert.That(symbols.Vector3).IsNull();
            await Assert.That(symbols.Vector4).IsNull();
            await Assert.That(symbols.Quaternion).IsNull();
            await Assert.That(symbols.NumericsComponents(null)).IsNull();
        }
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
