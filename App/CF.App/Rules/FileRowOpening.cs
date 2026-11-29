namespace CF.App.Rules;

/// <summary>
/// What a rule of .editorconfig does when its row asks for its page: it is chosen in the list and its page opens.
/// </summary>
internal sealed class FileRowOpening
{
    private readonly RulesViewModel _model;
    private readonly FileRuleRowViewModel _row;

    public FileRowOpening(RulesViewModel model, FileRuleRowViewModel row)
    {
        _model = model;
        _row = row;
    }

    /// <summary>
    /// Chooses the row and opens its page.
    /// </summary>
    public void Open()
    {
        _model.SelectedItem = _row;
        _model.OpenSelectedRule();
    }
}