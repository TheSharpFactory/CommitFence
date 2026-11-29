namespace CF.App.Review;

/// <summary>
/// What one entry of the folder picker is made of: its kind, its words, its note, its path, and whether it is ticked.
/// </summary>
internal sealed class FolderPickerEntryParts
{
    public FolderPickerEntryKind Kind { get; init; }

    public string Label { get; init; }

    public string Note { get; init; }

    public string Path { get; init; }

    public bool IsTicked { get; init; }
}