using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Rules.Page;

/// <summary>
/// One entry of a picker: a name, what kind of value it is (or a note), whether it is the current one, and whether it can
/// be chosen.
/// </summary>
internal sealed partial class PickerEntryViewModel : PickerItemViewModel
{
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    public PickerEntryViewModel(PickerEntryParts parts)
    {
        Key = parts.Key;
        Name = parts.Name;
        KindText = parts.KindText;
        Group = parts.Group;
        IsCurrent = parts.IsCurrent;
        IsDisabled = parts.IsDisabled;
    }

    /// <summary>
    /// What the entry stands for in the rule: a property name, an artifact type, a language, require or forbid.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// The kind of value ("number", "true or false"), or the note under require and forbid.
    /// </summary>
    public string KindText { get; }

    /// <summary>
    /// The label of the group the entry stands under; empty when the picker has no groups.
    /// </summary>
    public string Group { get; }

    public bool IsDisabled { get; }

    public bool IsEnabled
    {
        get
        {
            return !IsDisabled;
        }
    }

    public bool IsNormal
    {
        get
        {
            return !IsCurrent;
        }
    }
}