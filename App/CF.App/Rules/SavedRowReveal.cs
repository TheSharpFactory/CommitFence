namespace CF.App.Rules;

/// <summary>
/// Brings the row of a rule that was just saved into view in the list, when it is still the row that is chosen.
/// </summary>
internal sealed class SavedRowReveal
{
    private readonly RuleListBox _rows;
    private readonly TeamRuleRowViewModel _row;

    public SavedRowReveal(RuleListBox rows, TeamRuleRowViewModel row)
    {
        _rows = rows;
        _row = row;
    }

    /// <summary>
    /// Scrolls the row into view when it is still chosen.
    /// </summary>
    public void Run()
    {
        if(ReferenceEquals(_rows.SelectedItem, _row))
            _rows.Reveal(_row);
    }
}