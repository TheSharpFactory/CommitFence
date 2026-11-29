using CF.Core.Findings;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// One finding of a review as the SARIF log lists it: the finding, and, when an allow comment set it aside, what the
/// comment said.
/// </summary>
internal sealed class SarifEntry
{
    public SarifEntry(Finding finding, ExemptedFinding exempted)
    {
        Finding = finding;
        Exempted = exempted;
    }

    public Finding Finding { get; }

    public ExemptedFinding Exempted { get; }
}