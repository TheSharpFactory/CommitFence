using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// Tries a saved rule with the edits the page held when the plan was made, on code.
/// </summary>
internal sealed class ChangedRuleTrial
{
    private readonly IRuleChanges _changes;
    private readonly string _ruleId;
    private readonly RuleChange _change;

    public ChangedRuleTrial(IRuleChanges changes, string ruleId, RuleChange change)
    {
        _changes = changes;
        _ruleId = ruleId;
        _change = change;
    }

    /// <summary>
    /// Runs the rule on the code.
    /// </summary>
    public TryAnswer Run(string code)
    {
        return _changes.TryChangedRule(_ruleId, _change, code);
    }
}