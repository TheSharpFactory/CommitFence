using System;

namespace CF.App.Exemptions;

/// <summary>
/// Carries the chosen rule to the action that narrows or opens it.
/// </summary>
internal sealed class ChosenRuleAction
{
    private readonly Action<ExemptionRuleInfo> _act;
    private readonly ExemptionRuleInfo _rule;

    public ChosenRuleAction(Action<ExemptionRuleInfo> act, ExemptionRuleInfo rule)
    {
        _act = act;
        _rule = rule;
    }

    public void Run()
    {
        _act(_rule);
    }
}