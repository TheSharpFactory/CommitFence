using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>A rule drafted or copied for insertion next to an existing rule.</summary>
internal sealed class AdjacentRule
{
    public AdjacentRule(RuleDraft draft)
    {
        Draft = draft;
    }

    public AdjacentRule(string newId)
    {
        NewId = newId;
        IsCopy = true;
    }

    public RuleDraft Draft { get; }

    public string NewId { get; }

    public bool IsCopy { get; }
}