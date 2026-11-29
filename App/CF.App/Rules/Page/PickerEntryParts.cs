
namespace CF.App.Rules.Page;

/// <summary>
/// What one entry of a picker is made of: its key, its name, the words for its kind, its group, whether it is the current one,
/// and whether it is disabled.
/// </summary>
internal sealed class PickerEntryParts
{
    public string Key { get; init; }

    public string Name { get; init; }

    public string KindText { get; init; }

    public string Group { get; init; }

    public bool IsCurrent { get; init; }

    public bool IsDisabled { get; init; }
}