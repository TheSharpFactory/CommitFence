using CF.App.Rules.Page;

namespace CF.App.Rules;

/// <summary>
/// Shows on the row of a rule whether its page holds edits that are not saved.
/// </summary>
internal sealed class RowEditsMark
{
    private readonly TeamRuleRowViewModel _row;
    private readonly RulePageViewModel _page;

    public RowEditsMark(TeamRuleRowViewModel row, RulePageViewModel page)
    {
        _row = row;
        _page = page;
    }

    /// <summary>
    /// Copies the page's state of edits to the row.
    /// </summary>
    public void Show()
    {
        _row.HasUnsavedEdits = _page.IsDirty;
    }
}