using CF.Core.Findings;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <summary>A current rule and how it affects a push.</summary>
public sealed record StatsRule
{
    /// <summary>Creates a stats rule.</summary>
    /// <param name="id">The identifier of the rule.</param>
    /// <param name="title">The title of the rule.</param>
    /// <param name="fromFile">Whether the rule comes from a tool settings file.</param>
    /// <param name="effect">The rule's push effect, or null when off.</param>
    public StatsRule(string id, string title, bool fromFile, Severity? effect)
    {
        Id = id;
        Title = title;
        FromFile = fromFile;
        Effect = effect;
    }

    /// <summary>The identifier of the rule.</summary>
    public string Id { get; init; }

    /// <summary>The title of the rule.</summary>
    public string Title { get; init; }

    /// <summary>Whether the rule comes from a tool settings file.</summary>
    public bool FromFile { get; init; }

    /// <summary>The rule's push effect, or null when off.</summary>
    public Severity? Effect { get; init; }

    /// <summary>The finding for a use that breaks a module direction.</summary>
    public static string LayerDirectionId { get; } = StructureRuleInfo.LayerDirectionId;

    /// <summary>The finding for an exemption without a reason.</summary>
    public static string MissingExemptionReasonId { get; } = "ALLOW001";
}