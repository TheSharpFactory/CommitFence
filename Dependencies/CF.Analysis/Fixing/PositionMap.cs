using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// Where a position of a text goes when changes are made to it, and where a position of the new text came from.
/// </summary>
internal sealed class PositionMap
{
    /// <param name="edits">The changes made, in the order they stand in the text and not touching one another.</param>
    public PositionMap(IReadOnlyList<TextEdit> edits)
    {
        Edits = edits;
    }

    /// <summary>The changes made, in the order they stand in the old text.</summary>
    public IReadOnlyList<TextEdit> Edits { get; }

    /// <summary>The position in the new text of a position of the old text; a position inside a replaced part goes to the start of what replaces it.</summary>
    /// <param name="oldPosition">The position in the old text.</param>
    public int ToNew(int oldPosition)
    {
        var shift = 0;

        foreach(var edit in Edits)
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

        foreach(var edit in Edits)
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

    /// <summary>
    /// The position in the old text of the end of a part of the new text; an end inside new text goes to the end of the part that
    /// new text replaced, so the part found in the old text holds all the part was made from.
    /// </summary>
    /// <param name="newEnd">The end in the new text: the first character after the part.</param>
    public int ToOldEnd(int newEnd)
    {
        var shift = 0;

        foreach(var edit in Edits)
        {
            var newStart = edit.Start + shift;
            var newEndOfEdit = newStart + edit.NewText.Length;

            if(newEnd <= newStart)
                break;

            if(newEnd >= newEndOfEdit)
            {
                shift += edit.NewText.Length - edit.Length;
                continue;
            }

            return edit.End;
        }

        return newEnd - shift;
    }
}