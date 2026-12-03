using System;
using System.Collections.Generic;
using System.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// Applies changes to a text.
/// </summary>
internal static class TextEditing
{
    /// <summary>
    /// The changes in the order they stand in the text.
    /// </summary>
    /// <param name="edits">The changes, in any order.</param>
    public static List<TextEdit> Sorted(IReadOnlyList<TextEdit> edits)
    {
        var sorted = new List<TextEdit>(edits);

        sorted.Sort(new TextEditOrder());

        return sorted;
    }

    /// <summary>
    /// The text with every change made. The changes must not touch one another.
    /// </summary>
    /// <param name="text">The text the changes were made for.</param>
    /// <param name="edits">The changes, in the order they stand in the text.</param>
    public static string Apply(string text, IReadOnlyList<TextEdit> edits)
    {
        var builder = new StringBuilder(text.Length + 64);
        var position = 0;

        foreach(var edit in edits)
        {
            builder.Append(text.AsSpan(position, edit.Start - position));
            builder.Append(edit.NewText);
            position = edit.End;
        }

        builder.Append(text.AsSpan(position));

        return builder.ToString();
    }

    /// <summary>
    /// Whether any change of the first list touches any change of the second.
    /// </summary>
    /// <param name="edits">The changes to look at.</param>
    /// <param name="taken">The changes already taken.</param>
    public static bool TouchesAny(IReadOnlyList<TextEdit> edits, IReadOnlyList<TextEdit> taken)
    {
        foreach(var edit in edits)
        {
            foreach(var other in taken)
            {
                if(edit.Touches(other))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether any two changes of the list touch.
    /// </summary>
    /// <param name="edits">The changes, in the order they stand in the text.</param>
    public static bool TouchEachOther(IReadOnlyList<TextEdit> edits)
    {
        for(var i = 1; i < edits.Count; i++)
        {
            if(edits[i - 1].Touches(edits[i]))
                return true;
        }

        return false;
    }
}