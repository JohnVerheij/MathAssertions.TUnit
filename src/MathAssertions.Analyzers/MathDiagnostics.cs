using Microsoft.CodeAnalysis;

namespace MathAssertions.Analyzers;

/// <summary>The diagnostics the analyzer reports. Their IDs are listed in AnalyzerReleases.Shipped.md.</summary>
internal static class MathDiagnostics
{
    /// <summary>The category of every diagnostic.</summary>
    private const string Category = "MathAssertions";

    /// <summary>The address of the README section of a rule, without the rule's anchor.</summary>
    private const string HelpLinkBase = "https://mathassertions.dev/#";

    /// <summary>The ID of <see cref="ComponentsAssertedOneByOne"/>, which the code fix names too.</summary>
    internal const string ComponentsAssertedOneByOneId = "MATHA001";

    /// <summary>Consecutive tolerance assertions that together assert every component of one value.</summary>
    internal static readonly DiagnosticDescriptor ComponentsAssertedOneByOne = new(
        id: ComponentsAssertedOneByOneId,
        title: "Components of one value asserted one by one",
        messageFormat: "The components of '{0}' are asserted one by one: assert the value in one statement, '{1}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Separate assertions on the components of one value stop at the first component that is out of tolerance. One IsApproximatelyEqualTo on the whole value compares every component with the same absolute tolerance, and its failure lists the difference of each component.",
        helpLinkUri: HelpLinkBase + "matha001");
}
