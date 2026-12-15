using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace MathAssertions.Analyzers;

/// <summary>
/// Reports <c>MATHA001</c> (info) on two or more consecutive statements of one block that assert the components of one
/// value one by one, each <c>await Assert.That(R.C).IsEqualTo(e).Within(t);</c> or
/// <c>await Assert.That(R.C).IsApproximatelyEqualTo(e, t);</c> (or a static call of either method that passes the source
/// first), with the same receiver <c>R</c> (free of side effects, compared as written), the same tolerance <c>t</c> and a
/// different component <c>C</c> each, when together they assert every component of <c>R</c>'s type: <c>X</c> and
/// <c>Y</c> of a <c>Vector2</c>, <c>X</c>, <c>Y</c> and <c>Z</c> of a <c>Vector3</c>, <c>X</c>, <c>Y</c>, <c>Z</c> and
/// <c>W</c> of a <c>Vector4</c> or a <c>Quaternion</c>, and those of another type whose <c>X</c>, <c>Y</c> and <c>Z</c>
/// are <see langword="double"/> and that has no <c>W</c> or a <see langword="double"/> one. Every expected value is free of side effects (a constant, a read, or a built-in operator,
/// a conversion or a <c>Math</c> method on such values), as one assertion reads the value before it evaluates them, in
/// another order; and every expected value but the first statement's cannot throw, as one assertion evaluates them all
/// before it checks a component (see <see cref="ValueEvaluator"/>). A statement with a syntax error, a comment or a
/// directive inside it, or a label passed explicitly is not part of a group, and a group whose single assertion would
/// call another <c>IsApproximatelyEqualTo</c> than this package's is not reported. The diagnostic is on the first
/// statement, with the others as additional locations.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ComponentsAssertedOneByOneAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [MathDiagnostics.ComponentsAssertedOneByOne];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var symbols = MathSymbols.Create(start.Compilation);
            if (symbols.Assert is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(block => Analyze(block, symbols), SyntaxKind.Block);
        });
    }

    /// <summary>Reports the groups of one block.</summary>
    /// <param name="context">The context of the block.</param>
    /// <param name="symbols">The symbols of the compilation.</param>
    private static void Analyze(SyntaxNodeAnalysisContext context, MathSymbols symbols)
    {
        foreach (var group in ComponentGroup.Find(context.Node, context.SemanticModel, symbols, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                MathDiagnostics.ComponentsAssertedOneByOne,
                group.First.Statement.GetLocation(),
                group.Assertions.Skip(1).Select(static assertion => assertion.Statement.GetLocation()),
                group.First.ReceiverText,
                "await " + group.Render(forMessage: true)));
        }
    }
}
