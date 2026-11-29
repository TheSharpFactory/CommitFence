using CF.Core.Findings;

namespace CF.Cli.Commands;

/// <summary>
/// A finding together with one tree the review reported it in: what a fix is prepared from.
/// </summary>
internal sealed class FixCandidate
{
    public FixCandidate(Finding finding, string tree)
    {
        Finding = finding;
        Tree = tree;
    }

    public Finding Finding { get; }

    public string Tree { get; }
}