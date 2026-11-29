using CF.App.Rules.Page;

namespace CF.App.Rules;

internal sealed class DraftRuleRowViewModel : RuleListItemViewModel
{
    public DraftRuleRowViewModel(RulePageViewModel page)
    {
        Page = page;
    }

    public RulePageViewModel Page { get; }
}