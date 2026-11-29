namespace CF.App.Rules;

/// <summary>
/// A line of words under a group heading where its rows would be: no rule yet, or none that the filter lets through.
/// </summary>
internal sealed class GroupNoteViewModel : RuleListItemViewModel
{
    public GroupNoteViewModel(string text, bool followsFilter, RulesViewModel model = null)
    {
        Text = text;
        FollowsFilter = followsFilter;
        Model = model;
    }

    public string Text { get; }

    /// <summary>
    /// The Rules screen, when the line is the one that offers the setup; nothing for any other line.
    /// </summary>
    public RulesViewModel Model { get; }

    public bool OffersSetup
    {
        get
        {
            return Model != null;
        }
    }

    /// <summary>
    /// Whether the line answers the filter (drawn small) rather than says there are no rules at all.
    /// </summary>
    public bool FollowsFilter { get; }

    public bool IsPlain
    {
        get
        {
            return !FollowsFilter && !OffersSetup;
        }
    }
}