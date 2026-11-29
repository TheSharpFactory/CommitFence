using System.Collections.Generic;
using System.Text;

namespace CF.App.Review;

/// <summary>A line in the patch, including its gutter and the changed span in its code.</summary>
internal sealed class FixDiffLine
{
    public FixDiffLine(int? oldLine, int? newLine, IReadOnlyList<CodeSegment> parts)
    {
        OldLine = oldLine;
        NewLine = newLine;
        Parts = parts;

        var text = new StringBuilder();

        foreach(var part in parts)
        {
            text.Append(part.Text);
        }

        Text = text.ToString();
    }

    public int? OldLine { get; }
    public int? NewLine { get; }
    public IReadOnlyList<CodeSegment> Parts { get; }
    public string Text { get; }
    public int MarkStart { get; private set; }
    public int MarkLength { get; private set; }
    public string PlaceLabel { get; set; } = string.Empty;

    public bool HasPlaceLabel
    {
        get { return PlaceLabel.Length > 0; }
    }

    public bool IsAdded
    {
        get { return !OldLine.HasValue; }
    }

    public bool IsRemoved
    {
        get { return !NewLine.HasValue; }
    }

    public void Mark(int start, int length)
    {
        MarkStart = start;
        MarkLength = length;
    }
}