using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// Tries a rule that is not saved yet on code, as the page held it when the plan was made.
/// </summary>
internal sealed class NewRuleTrial
{
    private readonly IRuleChanges _changes;
    private readonly RuleDraft _draft;

    public NewRuleTrial(IRuleChanges changes, RuleDraft draft)
    {
        _changes = changes;
        _draft = draft;
    }

    /// <summary>
    /// Runs the rule on the code.
    /// </summary>
    public TryAnswer Run(string code)
    {
        return _changes.TryNewRule(_draft, code);
    }
}