using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Code;

namespace CF.Core.Setup;

/// <summary>The part of a file that helps explain a check.</summary>
public sealed record DoctorExcerpt
{
    /// <summary>
    /// Creates the excerpt.
    /// </summary>
    /// <param name="path">The full file path.</param>
    /// <param name="line">The 1-based line in question, when known.</param>
    /// <param name="lines">The numbered lines to show.</param>
    /// <param name="relatedLine">A second line in question, when the finding names two.</param>
    public DoctorExcerpt(string path, int? line, IReadOnlyList<FileLine> lines, int? relatedLine = null)
    {
        Path = path;
        Line = line;
        Lines = lines;
        RelatedLine = relatedLine;
    }

    /// <summary>The full file path.</summary>
    public string Path { get; }

    /// <summary>The 1-based line in question, when known.</summary>
    public int? Line { get; }

    /// <summary>The numbered lines to show.</summary>
    public IReadOnlyList<FileLine> Lines { get; }

    /// <summary>A second line in question, when the finding names two.</summary>
    public int? RelatedLine { get; init; }

    /// <summary>Whether the finding points to this line.</summary>
    /// <param name="number">The 1-based number of the line.</param>
    /// <returns>True when the line is one of the lines in question.</returns>
    public bool Marks(int number)
    {
        return number == Line || number == RelatedLine;
    }

    /// <summary>Shows the marked lines with three lines of context, or the start of the file.</summary>
    /// <param name="path">The full file path.</param>
    /// <param name="lines">The lines of the file.</param>
    /// <param name="line">The 1-based line in question, when known.</param>
    /// <param name="relatedLine">A second line in question, when the finding names two.</param>
    /// <returns>The excerpt around the lines in question.</returns>
    public static DoctorExcerpt Around(string path, IReadOnlyList<string> lines, int? line, int? relatedLine = null)
    {
        var first = 1;
        var last = 5;
        var anchorLine = line;

        if(!anchorLine.HasValue)
            anchorLine = relatedLine;

        if(anchorLine.HasValue)
        {
            var anchor = anchorLine.Value;
            var other = relatedLine.HasValue ? relatedLine.Value : anchor;

            first = Math.Max(1, Math.Min(anchor, other) - 3);
            last = Math.Max(anchor, other) + 3;
        }

        return new DoctorExcerpt(path, line, NumberedLines(lines, first, Math.Min(lines.Count, last)), relatedLine);
    }

    /// <summary>Shows the opening of a hook as it is and with its review command moved.</summary>
    internal static HookMoveExcerpts HookMove(string path, IReadOnlyList<string> lines, int cause, int hook)
    {
        var last = Math.Min(lines.Count, hook + 3);
        var current = new DoctorExcerpt(path, hook, NumberedLines(lines, 1, last), cause);

        // Moving under line one would leave the command that caused the finding ahead of the hook.
        if(cause == 1)
            return new HookMoveExcerpts(current, null);

        var reordered = lines.Take(last).ToList();

        reordered.RemoveAt(hook - 1);
        reordered.Insert(1, lines[hook - 1]);

        return new HookMoveExcerpts(current, new DoctorExcerpt(path, 2, NumberedLines(reordered, 1, last)));
    }

    internal static HookAddition HookInsert(HookEdit edit)
    {
        var updated = ReadLines(edit.Updated);

        return new HookAddition(edit.Kind, edit.ShownPath, new DoctorExcerpt(edit.Path, null, NumberedLines(edit.Lines, 1, edit.Lines.Count)),
            new DoctorExcerpt(edit.Path, edit.InsertionLine, NumberedLines(updated, 1, updated.Count)));
    }

    private static List<FileLine> NumberedLines(IReadOnlyList<string> lines, int first, int last)
    {
        var excerpt = new List<FileLine>();

        for(var number = first; number <= last; number++)
        {
            excerpt.Add(new FileLine(number, lines[number - 1]));
        }

        return excerpt;
    }

    /// <summary>Splits text into file lines.</summary>
    /// <param name="text">The text of a file, with any line endings.</param>
    /// <returns>The lines of the text, without the empty piece after a last line ending.</returns>
    public static IReadOnlyList<string> ReadLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.ReplaceLineEndings("\n").AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);
            lines.Add(line.ToString());
        }

        return lines;
    }
}