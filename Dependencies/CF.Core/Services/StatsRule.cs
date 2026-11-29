using CF.Core.Findings;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <summary>A current rule and how it affects a push.</summary>
public sealed record StatsRule(string Id, string Title, bool FromFile, Severity? Effect)
{
    /// <summary>The finding for a use that breaks a module direction.</summary>
    public static string LayerDirectionId { get; } = StructureRuleInfo.LayerDirectionId;

    /// <summary>The finding for an exemption without a reason.</summary>
    public static string MissingExemptionReasonId { get; } = "ALLOW001";
}