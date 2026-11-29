using CF.Core.Code;
using CF.Core.Findings;

namespace CF.App.Tests.Support;

/// <summary>
/// A rule of .editorconfig the tests are written with: its id, its title, its state, how it weighs, its line, and the setting
/// written on that line.
/// </summary>
internal sealed class FileRuleSample
{
    public string Id { get; init; }

    public string Title { get; init; }

    public FileRuleState State { get; init; }

    public Severity? Severity { get; init; }

    public int Line { get; init; }

    public string Setting { get; init; } = "error";
}