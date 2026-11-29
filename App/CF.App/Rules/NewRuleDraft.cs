using System.ComponentModel;
using CF.App.Rules.Page;
using CF.Core.Rules;

namespace CF.App.Rules;

/// <summary>
/// The new rule that is being written: its page and its row in the list. It is begun, or made as a copy of a rule, kept while it
/// is not saved, and dropped when it is discarded or saved. It reads and changes the screen's own model.
/// </summary>
internal sealed class NewRuleDraft
{
    private readonly RulesViewModel _model;
    private readonly RuleCatalog _catalog;
    private RuleListItemViewModel _before;

    public NewRuleDraft(RulesViewModel model, RuleCatalog catalog)
    {
        _model = model;
        _catalog = catalog;
    }

    /// <summary>
    /// The page of the new rule; nothing while none is being written.
    /// </summary>
    public RulePageViewModel Page { get; private set; }

    /// <summary>
    /// The row of the new rule in the list; nothing while none is being written.
    /// </summary>
    public DraftRuleRowViewModel Row { get; private set; }

    /// <summary>
    /// Whether a new rule is being written and has edits that are not saved.
    /// </summary>
    public bool IsDirty
    {
        get
        {
            return Page != null && Page.IsDirty;
        }
    }

    /// <summary>
    /// Whether the new rule being written has this id, which a save has just given a place in the file.
    /// </summary>
    public bool HasId(string ruleId)
    {
        return Page != null && Page.Id == ruleId;
    }

    /// <summary>
    /// Opens a page for a new rule, with an identifier no rule has. The new rule that was begun and not saved is the one
    /// that opens again.
    /// </summary>
    public void Begin()
    {
        if(Page == null)
            Page = NewPage();

        Show(Page);
    }

    /// <summary>
    /// Opens a page for a new rule that is a copy of a rule: the same sentence and effect. Saving it puts it right after the rule it
    /// copies.
    /// </summary>
    public void BeginCopy(RuleDefinition source)
    {
        Page = NewPage();
        Page.FillFrom(source);
        Show(Page);
    }

    /// <summary>
    /// Drops the new rule that was being written, and chooses the rule that was open before it, or the first one.
    /// </summary>
    public void Discard()
    {
        Release();
        _model.ClearUnfinishedDraftBanner();
        _model.IsDraftOpen = false;
        _model.IsPageOpen = false;
        _model.Rebuild();

        var previous = _before;

        _before = null;
        _model.SelectedItem = RowAfterDiscard(previous);
        _model.IsPageOpen = _model.IsOnePane && ReferenceEquals(_model.SelectedItem, previous) && previous != null;
    }

    /// <summary>
    /// The new rule was saved: its page and row are the saved rule's now, and nothing is left of the draft.
    /// </summary>
    public void Saved()
    {
        Release();
        _before = null;
    }

    private RulePageViewModel NewPage()
    {
        return new RulePageViewModel(_catalog, _model, RuleIdNames.Next(_model.Team.Definitions), null);
    }

    private void Show(RulePageViewModel page)
    {
        if(Row == null)
            _before = _model.Opening.OpenItem;

        _model.Team.Heading.Open();

        if(Row == null || Row.Page != page)
        {
            Row = new DraftRuleRowViewModel(page);
            page.PropertyChanged += OnPageChanged;
        }

        var row = Row;

        _model.IsDraftOpen = true;
        _model.Rebuild();
        _model.SelectedItem = _model.Items.Contains(row) ? row : null;
        _model.IsPageOpen = true;
    }

    private void Release()
    {
        if(Page != null)
            Page.PropertyChanged -= OnPageChanged;

        Page = null;
        Row = null;
    }

    private void OnPageChanged(object sender, PropertyChangedEventArgs e)
    {
        if(e.PropertyName == nameof(RulePageViewModel.Id))
            _model.RefreshIdClash();
    }

    private RuleListItemViewModel RowAfterDiscard(RuleListItemViewModel previous)
    {
        if(previous != null && _model.Items.Contains(previous))
            return previous;

        foreach(var item in _model.Items)
        {
            if(RuleOpening.IsRuleRow(item))
                return item;
        }

        return null;
    }
}