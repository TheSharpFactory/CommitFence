using CF.Core.Findings;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>A rule's description, link and effect for either Dashboard list.</summary>
internal sealed record DashboardRuleRow
{
    public DashboardRuleRow(string id, StatsRule rule, long count, long maximum)
    {
        Id = id;
        Rule = rule;
        Count = count;
        Maximum = maximum;
    }

    public string Id { get; }

    public StatsRule Rule { get; }

    public long Count { get; }

    public long Maximum { get; }

    public string Title
    {
        get { return Rule != null && Rule.Title != null ? Rule.Title : Id; }
    }

    public bool CanOpen
    {
        get { return Rule != null; }
    }

    public bool Unlisted
    {
        get { return Rule == null; }
    }

    public bool FromFile
    {
        get { return Rule != null && Rule.FromFile; }
    }

    public bool FromTeam
    {
        get { return !FromFile; }
    }

    public bool Blocks
    {
        get { return Rule != null && Rule.Effect == Severity.Block; }
    }

    public bool Warns
    {
        get { return Rule != null && Rule.Effect == Severity.Warn; }
    }

    public bool Off
    {
        get { return Rule != null && !Rule.Effect.HasValue; }
    }

    /// <summary>"Off" after the title, 6 apart: two no-break spaces keep it with the title's last word.</summary>
    public string OffTail
    {
        get { return Off ? "  " + Effect : string.Empty; }
    }

    public bool NeutralBar
    {
        get { return Off || Unlisted; }
    }

    public string Effect
    {
        get
        {
            if(Rule == null || !Rule.Effect.HasValue)
                return "Off";

            switch(Rule.Effect.Value)
            {
                case Severity.Block:
                    return "Blocks";
                case Severity.Warn:
                    return "Warns";
                default:
                    return "Off";
            }
        }
    }

    public double Share
    {
        get { return Maximum > 0 ? (double)Count / Maximum : 0; }
    }

    public string SpokenName
    {
        get { return $"{Id} {Title}{(CanOpen ? ", " + Effect : string.Empty)}{(Count > 0 ? $", {Count} findings" : string.Empty)}"; }
    }
}