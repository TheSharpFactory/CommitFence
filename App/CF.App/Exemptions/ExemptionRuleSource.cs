namespace CF.App.Exemptions;

/// <summary>
/// Where a rule an exemption names lives.
/// </summary>
internal enum ExemptionRuleSource
{
    /// <summary>The repository does not have the rule.</summary>
    Unknown,

    /// <summary>A team rule of commitfence.json.</summary>
    Custom,

    /// <summary>A rule of .editorconfig.</summary>
    File
}