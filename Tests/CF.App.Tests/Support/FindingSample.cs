using CF.Core.Findings;

namespace CF.App.Tests.Support;

/// <summary>
/// A finding the tests are written with: its file, its line, its rule, how it weighs, its message, and where its rule comes
/// from.
/// </summary>
internal sealed class FindingSample
{
    public string File { get; init; }

    public int Line { get; init; }

    public string RuleId { get; init; }

    public Severity Severity { get; init; }

    public string Message { get; init; } = "A finding.";

    public FindingSource Source { get; init; } = FindingSource.CodeRule;
}