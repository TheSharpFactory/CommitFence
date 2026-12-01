using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// Where a position of a text goes when changes are made to it, and where a position of the new text came from.
/// </summary>
internal sealed class PositionMap
{
    private readonly IReadOnlyList<TextEdit> _edits;

    /// <param name="edits">The changes made, in the order they stand in the text and not touching one another.</param>
    public PositionMap(IReadOnlyList<TextEdit> edits)
    {
        _edits = edits;
    }

    /// <summary>The position in the new text of a position of the old text; a position inside a replaced part goes to the start of what replaces it.</summary>
    /// <param name="oldPosition">The position in the old text.</param>
    public int ToNew(int oldPosition)
    {
        var shift = 0;

        foreach(var edit in _edits)
        {
            if(oldPosition < edit.Start)
                break;

            if(oldPosition >= edit.End)
            {
                shift += edit.NewText.Length - edit.Length;
                continue;
            }

            return edit.Start + shift;
        }

        return oldPosition + shift;
    }

    /// <summary>The position in the old text of a position of the new text; a position inside new text goes to where the new text was put.</summary>
    /// <param name="newPosition">The position in the new text.</param>
    public int ToOld(int newPosition)
    {
        var shift = 0;

        foreach(var edit in _edits)
        {
            var newStart = edit.Start + shift;
            var newEnd = newStart + edit.NewText.Length;

            if(newPosition < newStart)
                break;

            if(newPosition >= newEnd)
            {
                shift += edit.NewText.Length - edit.Length;
                continue;
            }

            return edit.Start;
        }

        return newPosition - shift;
    }
}