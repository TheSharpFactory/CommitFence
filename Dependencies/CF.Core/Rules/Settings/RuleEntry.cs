namespace CF.Core.Rules.Settings;

/// <summary>
/// One entry of the repository file's own <c>rules</c> list: a whole rule, or an on/off entry that switches a shared
/// rule on or off and holds nothing but an id and <c>enabled</c>.
/// </summary>
public sealed class RuleEntry
{
    private RuleEntry(string id, RuleDefinition rule, bool switchedOn)
    {
        Id = id;
        Rule = rule;
        SwitchedOn = switchedOn;
    }

    /// <summary>
    /// The identifier the entry is for.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// The whole rule; nothing for an on/off entry.
    /// </summary>
    public RuleDefinition Rule { get; }

    /// <summary>
    /// Whether an on/off entry switches its shared rule on; false for off. Meaningless for a whole rule.
    /// </summary>
    public bool SwitchedOn { get; }

    /// <summary>
    /// True for an entry that only switches a shared rule on or off.
    /// </summary>
    public bool IsSwitch
    {
        get { return Rule == null; }
    }

    /// <summary>
    /// An entry that holds a whole rule.
    /// </summary>
    /// <param name="rule">The complete rule to store.</param>
    /// <returns>An entry holding that rule.</returns>
    public static RuleEntry ForRule(RuleDefinition rule)
    {
        return new RuleEntry(rule.Id, rule, rule.Enabled);
    }

    /// <summary>
    /// An on/off entry for the shared rule with this id.
    /// </summary>
    /// <param name="id">The shared rule identifier.</param>
    /// <param name="switchedOn">Whether to enable the rule.</param>
    /// <returns>An entry holding only the switch for that rule.</returns>
    public static RuleEntry ForSwitch(string id, bool switchedOn)
    {
        return new RuleEntry(id, null, switchedOn);
    }
}