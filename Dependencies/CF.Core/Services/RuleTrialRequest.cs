using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>
/// A trial of a saved rule as it would stand after a change: the settings file and the rule, the change, and the pasted
/// code to try it on.
/// </summary>
public sealed class RuleTrialRequest
{
    /// <summary>The path of the settings file that holds the rule.</summary>
    public string SettingsPath { get; init; }

    /// <summary>The id of the rule.</summary>
    public string RuleId { get; init; }

    /// <summary>The change, applied as a save would apply it but not saved.</summary>
    public RuleChange Change { get; init; }

    /// <summary>The pasted code the rule is tried on.</summary>
    public string SourceText { get; init; }
}