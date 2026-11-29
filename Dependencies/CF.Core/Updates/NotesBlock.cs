namespace CF.Core.Updates;

/// <summary>
/// A paragraph, a list item or a heading of the release text.
/// </summary>
internal sealed class NotesBlock
{
    public string Text { get; set; } = string.Empty;

    public string Marked { get; set; } = string.Empty;

    public bool IsHeading { get; init; }

    public bool IsListItem { get; init; }
}