using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MathAssertions.Analyzers;
using MathAssertions.CodeFixes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace MathAssertions.TUnit.Tests.Analyzers;

/// <summary>
/// Compiles C# snippets against the assemblies this test runs with (the BCL, TUnit and MathAssertions.TUnit), runs the
/// analyzer on them, and applies its code fix in a workspace. A snippet marks each expected diagnostic as
/// <c>{|MATHA001:code|}</c>. A snippet must compile without errors, and so must the code after a fix, so a test cannot
/// pass on code a consumer could not write.
/// </summary>
internal static class AnalyzerHarness
{
    /// <summary>The using directives every snippet starts with.</summary>
    internal const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Numerics;
        using System.Threading.Tasks;
        using TUnit.Assertions;
        using TUnit.Assertions.Core;
        using TUnit.Assertions.Extensions;

        """;

    /// <summary>The path of the first snippet file.</summary>
    private const string FirstPath = "/0/Test0.cs";

    /// <summary>The paths of the assemblies the test runs with, the test assembly itself left out.</summary>
    private static readonly string[] PlatformPaths =
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(static path => !string.Equals(Path.GetFileName(path), "MathAssertions.TUnit.Tests.dll", StringComparison.OrdinalIgnoreCase))];

    /// <summary>The metadata of <see cref="PlatformPaths"/>, created once.</summary>
    private static readonly Lazy<MetadataReference[]> Platform =
        new(static () => [.. PlatformPaths.Select(static path => MetadataReference.CreateFromFile(path))]);

    /// <summary>The options every snippet compiles with.</summary>
    private static readonly CSharpCompilationOptions Options =
        new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

    /// <summary>The parse options every snippet compiles with.</summary>
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    /// <summary>Runs the analyzer on the marked snippet and checks that it reports exactly the marked diagnostics.</summary>
    /// <param name="markup">The marked source.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    internal static Task VerifyAsync(string markup, CancellationToken cancellationToken)
        => VerifyAsync(markup, static _ => true, cancellationToken);

    /// <summary>Runs the analyzer on the marked snippet compiled against the assemblies that <paramref name="reference"/>
    /// keeps, and checks that it reports exactly the marked diagnostics, each with its descriptor's default severity.</summary>
    /// <param name="markup">The marked source.</param>
    /// <param name="reference">Selects the assemblies to reference, by file name.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    internal static async Task VerifyAsync(string markup, Func<string, bool> reference, CancellationToken cancellationToken)
    {
        var (text, marks) = ParseMarkup(markup);
        var compilation = Compile(text, reference, cancellationToken);
        ThrowOnErrors(compilation, "The snippet does not compile", cancellationToken);

        var diagnostics = await AnalyzeAsync(compilation, cancellationToken);
        var expected = marks
            .Select(static mark => Describe(mark.Id, MathDiagnostics.ComponentsAssertedOneByOne.DefaultSeverity, FirstPath, mark.Span))
            .Order(StringComparer.Ordinal)
            .ToList();
        var actual = diagnostics
            .Select(static d => Describe(d.Id, d.Severity, d.Location.SourceTree!.FilePath, d.Location.SourceSpan))
            .Order(StringComparer.Ordinal)
            .ToList();

        if (!actual.SequenceEqual(expected, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                "The diagnostics differ.\nExpected:\n" + string.Join('\n', expected) + "\nActual:\n" + string.Join('\n', actual)
                + "\nMessages:\n" + string.Join('\n', diagnostics.Select(static d => d.ToString())));
        }
    }

    /// <summary>Runs the analyzer on one snippet and returns its diagnostics, for checks of the message and the additional
    /// locations.</summary>
    /// <param name="source">The source, without markup.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The diagnostics, in source order.</returns>
    internal static async Task<IReadOnlyList<Diagnostic>> DiagnosticsAsync(string source, CancellationToken cancellationToken)
    {
        var compilation = Compile(source, static _ => true, cancellationToken);
        ThrowOnErrors(compilation, "The snippet does not compile", cancellationToken);
        return await AnalyzeAsync(compilation, cancellationToken);
    }

    /// <summary>Runs the analyzer on a snippet with errors, as an IDE does on code being typed, and returns the compiler's
    /// errors and the analyzer's diagnostics; analyzer exceptions fail the test.</summary>
    /// <param name="source">The source, without markup.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The errors and the diagnostics, in source order.</returns>
    internal static async Task<(IReadOnlyList<Diagnostic> Errors, IReadOnlyList<Diagnostic> Diagnostics)> DiagnosticsOfCodeWithErrorsAsync(string source, CancellationToken cancellationToken)
    {
        var compilation = Compile(source, static _ => true, cancellationToken);
        var errors = compilation.GetDiagnostics(cancellationToken).Where(static d => d.Severity is DiagnosticSeverity.Error).ToList();
        return (errors, await AnalyzeAsync(compilation, cancellationToken));
    }

    /// <summary>
    /// Checks the marked diagnostics of <paramref name="markup"/>, applies the code fix of each, one after the other on the
    /// fixed code, and checks the text after the fixes. The fixed code must compile and must have no diagnostic left.
    /// </summary>
    /// <param name="markup">The marked source.</param>
    /// <param name="fixedSource">The exact text after the fixes.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    internal static async Task VerifyFixAsync(string markup, string fixedSource, CancellationToken cancellationToken)
    {
        await VerifyAsync(markup, cancellationToken);
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, ParseMarkup(markup).Text);
        var rounds = 0;
        while (await DocumentDiagnosticsAsync(document, cancellationToken) is [var diagnostic, ..])
        {
            if (++rounds > 10)
            {
                throw new InvalidOperationException("The fixes do not remove the diagnostics: " + diagnostic);
            }

            var actions = await CodeFixesAsync(document, diagnostic, cancellationToken);
            if (actions.Count != 1)
            {
                throw new InvalidOperationException("Expected one code fix for " + diagnostic + ", found " + actions.Count.ToString(CultureInfo.InvariantCulture));
            }

            document = await ApplyAsync(document, actions[0], cancellationToken);
        }

        await CheckFixedAsync(document, fixedSource, cancellationToken);
    }

    /// <summary>Applies the fix-all of the code fix to the whole document, handing it the analyzer's diagnostics, and checks
    /// the text after it.</summary>
    /// <param name="source">The source, without markup.</param>
    /// <param name="fixedSource">The exact text after the fixes.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    internal static Task VerifyFixAllAsync(string source, string fixedSource, CancellationToken cancellationToken)
        => VerifyFixAllAsync(source, fixedSource, static _ => [], cancellationToken);

    /// <summary>Applies the fix-all of the code fix to the whole document, handing it the analyzer's diagnostics and one
    /// more at each node that <paramref name="stale"/> selects, as one left from an earlier analysis of the code, and
    /// checks the text after it.</summary>
    /// <param name="source">The source, without markup.</param>
    /// <param name="fixedSource">The exact text after the fixes.</param>
    /// <param name="stale">Selects the nodes of the document's root that get a diagnostic the analyzer does not report.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    internal static async Task VerifyFixAllAsync(string source, string fixedSource, Func<SyntaxNode, IEnumerable<SyntaxNode>> stale, CancellationToken cancellationToken)
    {
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var root = (await document.GetSyntaxRootAsync(cancellationToken))!;
        IReadOnlyList<Diagnostic> diagnostics =
        [
            .. await DocumentDiagnosticsAsync(document, cancellationToken),
            .. stale(root).Select(static node => Diagnostic.Create(MathDiagnostics.ComponentsAssertedOneByOne, node.GetLocation(), "...", "...")),
        ];
        var provider = new ComponentsAssertedOneByOneCodeFixProvider();
        var context = new FixAllContext(
            document,
            provider,
            FixAllScope.Document,
            MathDiagnostics.ComponentsAssertedOneByOneId,
            [MathDiagnostics.ComponentsAssertedOneByOneId],
            new FixedDiagnostics(diagnostics),
            cancellationToken);
        var action = await provider.GetFixAllProvider().GetFixAsync(context)
            ?? throw new InvalidOperationException("The fix-all offers no action.");

        await CheckFixedAsync(await ApplyAsync(document, action, cancellationToken), fixedSource, cancellationToken);
    }

    /// <summary>Asks the code fix for its actions on <paramref name="diagnostic"/>.</summary>
    /// <param name="document">The document.</param>
    /// <param name="diagnostic">A diagnostic, possibly one the code no longer has.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The registered actions.</returns>
    internal static async Task<IReadOnlyList<CodeAction>> CodeFixesAsync(Document document, Diagnostic diagnostic, CancellationToken cancellationToken)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new ComponentsAssertedOneByOneCodeFixProvider().RegisterCodeFixesAsync(context);
        return actions;
    }

    /// <summary>Creates a workspace document with <paramref name="source"/>, compiled as the snippets are.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="source">The source.</param>
    /// <returns>The document.</returns>
    internal static Document CreateDocument(AdhocWorkspace workspace, string source)
    {
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Snippet",
            "Snippet",
            LanguageNames.CSharp,
            compilationOptions: Options,
            parseOptions: ParseOptions,
            metadataReferences: Platform.Value));
        return project.AddDocument("Test0.cs", SourceText.From(source), filePath: FirstPath);
    }

    /// <summary>Keeps every assembly except TUnit's and MathAssertions'.</summary>
    /// <param name="fileName">The assembly's file name.</param>
    /// <returns>Whether to reference it.</returns>
    internal static bool WithoutTestLibraries(string fileName)
        => !fileName.StartsWith("TUnit", StringComparison.Ordinal) && !fileName.StartsWith("MathAssertions", StringComparison.Ordinal);

    /// <summary>Gets the analyzer's diagnostics of a workspace document, in source order.</summary>
    /// <param name="document">The document.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The diagnostics.</returns>
    internal static async Task<IReadOnlyList<Diagnostic>> DocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        => await AnalyzeAsync((await document.Project.GetCompilationAsync(cancellationToken))!, cancellationToken);

    /// <summary>Applies a code action and returns the changed document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="action">The action.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The document after the action, simplified as an IDE applies it.</returns>
    private static async Task<Document> ApplyAsync(Document document, CodeAction action, CancellationToken cancellationToken)
    {
        var operations = await action.GetOperationsAsync(cancellationToken);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
    }

    /// <summary>Checks the text of a fixed document, that it compiles, and that the analyzer reports nothing on it.</summary>
    /// <param name="document">The fixed document.</param>
    /// <param name="fixedSource">The exact expected text.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    private static async Task CheckFixedAsync(Document document, string fixedSource, CancellationToken cancellationToken)
    {
        var text = (await document.GetTextAsync(cancellationToken)).ToString();
        if (!string.Equals(text, fixedSource, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The fixed code differs.\nExpected:\n" + fixedSource + "\nActual:\n" + text);
        }

        ThrowOnErrors((await document.Project.GetCompilationAsync(cancellationToken))!, "The fixed code does not compile", cancellationToken);
        var left = await DocumentDiagnosticsAsync(document, cancellationToken);
        if (left.Count != 0)
        {
            throw new InvalidOperationException("The fixed code still has diagnostics:\n" + string.Join('\n', left));
        }
    }

    /// <summary>Compiles a snippet.</summary>
    /// <param name="source">The source.</param>
    /// <param name="reference">Selects the assemblies to reference, by file name.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The compilation.</returns>
    private static CSharpCompilation Compile(string source, Func<string, bool> reference, CancellationToken cancellationToken)
        => CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(source, ParseOptions, FirstPath, cancellationToken: cancellationToken)],
            PlatformPaths.Zip(Platform.Value).Where(pair => reference(Path.GetFileName(pair.First))).Select(static pair => pair.Second),
            Options);

    /// <summary>Throws when a compilation has errors.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="what">What the exception says first.</param>
    /// <param name="cancellationToken">The test's token.</param>
    private static void ThrowOnErrors(Compilation compilation, string what, CancellationToken cancellationToken)
    {
        var errors = compilation.GetDiagnostics(cancellationToken).Where(static d => d.Severity is DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(what + ":\n" + string.Join('\n', errors));
        }
    }

    /// <summary>Runs the analyzer on a compilation; analyzer exceptions fail the test.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="cancellationToken">The test's token.</param>
    /// <returns>The diagnostics, in source order.</returns>
    private static async Task<IReadOnlyList<Diagnostic>> AnalyzeAsync(Compilation compilation, CancellationToken cancellationToken)
    {
        var exceptions = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
        var diagnostics = await compilation
            .WithAnalyzers([new ComponentsAssertedOneByOneAnalyzer()], new CompilationWithAnalyzersOptions(
                new AnalyzerOptions([]),
                onAnalyzerException: (exception, _, _) => exceptions.Enqueue(exception),
                concurrentAnalysis: true,
                logAnalyzerExecutionTime: false,
                reportSuppressedDiagnostics: false))
            .GetAnalyzerDiagnosticsAsync(cancellationToken);
        if (!exceptions.IsEmpty)
        {
            throw new AggregateException("The analyzer threw.", exceptions);
        }

        return [.. diagnostics.OrderBy(static d => d.Location.SourceSpan.Start)];
    }

    /// <summary>Describes a diagnostic for the comparison.</summary>
    /// <param name="id">The rule.</param>
    /// <param name="severity">The severity.</param>
    /// <param name="path">The file.</param>
    /// <param name="span">The span.</param>
    /// <returns>The description.</returns>
    private static string Describe(string id, DiagnosticSeverity severity, string path, TextSpan span)
        => string.Create(CultureInfo.InvariantCulture, $"{path}[{span.Start}..{span.End}) {id} {severity}");

    /// <summary>Removes the markers from a marked source and returns the marked spans.</summary>
    /// <param name="markup">The marked source.</param>
    /// <returns>The source and the marks.</returns>
    private static (string Text, List<(string Id, TextSpan Span)> Marks) ParseMarkup(string markup)
    {
        var text = new StringBuilder();
        var open = new Stack<(string Id, int Start)>();
        var marks = new List<(string Id, TextSpan Span)>();
        var i = 0;
        while (i < markup.Length)
        {
            if (string.CompareOrdinal(markup, i, "{|", 0, 2) == 0)
            {
                var colon = i + markup.AsSpan(i).IndexOf(':');
                open.Push((markup[(i + 2)..colon], text.Length));
                i = colon + 1;
            }
            else if (string.CompareOrdinal(markup, i, "|}", 0, 2) == 0)
            {
                var (id, start) = open.Pop();
                marks.Add((id, TextSpan.FromBounds(start, text.Length)));
                i += 2;
            }
            else
            {
                text.Append(markup[i]);
                i++;
            }
        }

        return (text.ToString(), marks);
    }

    /// <summary>Hands a fix-all the diagnostics found before it.</summary>
    /// <param name="diagnostics">The diagnostics of the document.</param>
    private sealed class FixedDiagnostics(IReadOnlyList<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        /// <inheritdoc/>
        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
            => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        /// <inheritdoc/>
        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            => Task.FromResult<IEnumerable<Diagnostic>>([]);

        /// <inheritdoc/>
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
    }
}
