using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using MathAssertions.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;

namespace MathAssertions.CodeFixes;

/// <summary>
/// The code fix of <c>MATHA001</c>: replaces the component assertions of one value with one assertion on the value,
/// <c>await Assert.That(R).IsApproximatelyEqualTo(new Vector3(eX, eY, eZ), t);</c> for a <c>System.Numerics</c> type
/// (the type named as the code can see it), or <c>await Assert.That((R.X, R.Y, R.Z)).IsApproximatelyEqualTo((eX, eY, eZ), t);</c>
/// for a type whose components are <see langword="double"/>. The expected values go in component order (<c>X</c>,
/// <c>Y</c>, <c>Z</c>, <c>W</c>): the analyzer reports only groups whose expected values are free of side effects, so
/// that their order changes nothing. <c>Assert.That</c> and the receiver are written on one line. The new statement keeps
/// the leading trivia of the first statement and the trailing trivia of the last. The fix finds the group again with
/// <see cref="ComponentGroup.FindAt"/>, which binds the single assertion where the group starts and keeps only a group
/// whose assertion calls this package's <c>IsApproximatelyEqualTo</c>, so the fix, and fix all, which asks for each
/// diagnostic's fix, never write a call that C# would bind to another method of that name.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ComponentsAssertedOneByOneCodeFixProvider))]
[Shared]
public sealed class ComponentsAssertedOneByOneCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = [MathDiagnostics.ComponentsAssertedOneByOneId];

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var document = context.Document;
        // A C# document always has a semantic model; the API returns null only for a document without syntax.
        var model = (await document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false))!;
        var root = await model.SyntaxTree.GetRootAsync(context.CancellationToken).ConfigureAwait(false);
        foreach (var diagnostic in context.Diagnostics)
        {
            if (ComponentGroup.FindAt(root, model, diagnostic.Location.SourceSpan, context.CancellationToken) is not { } group)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    "Assert '" + group.First.ReceiverText + "' in one IsApproximatelyEqualTo",
                    _ => Task.FromResult(document.WithSyntaxRoot(Fix(root, group))),
                    equivalenceKey: MathDiagnostics.ComponentsAssertedOneByOneId),
                diagnostic);
        }
    }

    /// <summary>Replaces the statements of a group with the single assertion.</summary>
    /// <param name="root">The root of the tree.</param>
    /// <param name="group">The group.</param>
    /// <returns>The new root.</returns>
    private static SyntaxNode Fix(SyntaxNode root, ComponentGroup group)
    {
        var block = group.First.Statement.Ancestors().OfType<BlockSyntax>().First();
        var statements = block.Statements;
        var first = statements.IndexOf(group.First.Statement);
        var end = first + group.Assertions.Count;
        var replacement = Replacement(group)
            .WithLeadingTrivia(group.First.Statement.GetLeadingTrivia())
            .WithTrailingTrivia(group.Assertions[group.Assertions.Count - 1].Statement.GetTrailingTrivia());
        var kept = statements
            .Select((statement, index) => index == first ? replacement : statement)
            .Where((_, index) => index <= first || index >= end);
        return root.ReplaceNode(block, block.WithStatements(SyntaxFactory.List(kept)));
    }

    /// <summary>Builds the single assertion, its <c>System.Numerics</c> type fully qualified and marked for
    /// simplification, so it reads as the code around it can name it (<c>Vector3</c> under <c>using System.Numerics;</c>,
    /// <c>System.Numerics.Vector3</c> without it).</summary>
    /// <param name="group">The group.</param>
    /// <returns>The statement, without trivia around it.</returns>
    private static StatementSyntax Replacement(ComponentGroup group)
    {
        var statement = SyntaxFactory.ParseStatement("await " + group.Render(forMessage: false) + ";");
        if (group.NumericsType is null)
        {
            return statement;
        }

        // The first object creation is the expected value: the receiver before it creates nothing, being free of side
        // effects.
        var type = statement.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().First().Type;
        return statement.ReplaceNode(type, type.WithAdditionalAnnotations(Simplifier.Annotation));
    }
}
