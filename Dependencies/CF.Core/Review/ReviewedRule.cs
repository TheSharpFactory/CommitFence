using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>The definition a review used for one finding.</summary>
public sealed record ReviewedRule
{
    /// <summary>Records the rule definition used by the review.</summary>
    /// <param name="team">The team's code rule, when one was used.</param>
    /// <param name="file">The rule from a tool settings file, when one was used.</param>
    public ReviewedRule(RuleDefinition team, FileRule file)
    {
        Team = team;
        File = file;
    }

    /// <summary>The team's code rule, when one was used.</summary>
    public RuleDefinition Team { get; init; }

    /// <summary>The rule from a tool settings file, when one was used.</summary>
    public FileRule File { get; init; }
}