using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CF.Core.Fixes;

/// <summary>
/// Builds the patch between two texts by comparing them line by line, in unified form with three lines of context. A line
/// ending counts as part of its line only for telling two lines apart: the patch shows the lines without their endings, and
/// marks a last line that has none.
/// </summary>
internal static class LinePatch
{
    private static int ContextLines { get; } = 3;

    private static string NoNewlineMark { get; } = "\\ No newline at end of file";

    /// <summary>
    /// The patch of the change from one text to another.
    /// </summary>
    /// <param name="file">The path of the file, as the headers name it.</param>
    /// <param name="before">The text before the change.</param>
    /// <param name="after">The text after the change.</param>
    /// <returns>The patch; empty when the lines of the two texts are the same once their endings are left out.</returns>
    public static string Build(string file, string before, string after)
    {
        var oldLines = SplitLines(before);
        var newLines = SplitLines(after);

        if(SameWithoutEndings(oldLines, newLines))
            return string.Empty;

        var rows = Compare(oldLines, newLines);
        var patch = new StringBuilder();
        var first = FirstChange(rows, 0);

        patch.Append("diff --git a/").Append(file).Append(" b/").Append(file).Append('\n');
        patch.Append("--- a/").Append(file).Append('\n');
        patch.Append("+++ b/").Append(file).Append('\n');

        while(first >= 0)
        {
            var last = LastChangeOfHunk(rows, first);
            var range = new HunkRange(Math.Max(0, first - ContextLines), Math.Min(rows.Count - 1, last + ContextLines));

            AppendHunk(patch, rows, range);
            first = FirstChange(rows, last + 1);
        }

        return patch.ToString();
    }

    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        var rest = text.AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOf('\n');
            var length = end < 0 ? rest.Length : end + 1;

            lines.Add(rest.Slice(0, length).ToString());
            rest = rest.Slice(length);
        }

        return lines;
    }

    private static ReadOnlySpan<char> WithoutEnding(string line)
    {
        var text = line.AsSpan();

        if(text.EndsWith("\r\n", StringComparison.Ordinal))
            return text.Slice(0, text.Length - 2);

        if(text.EndsWith("\n", StringComparison.Ordinal))
            return text.Slice(0, text.Length - 1);

        return text;
    }

    private static bool SameWithoutEndings(List<string> oldLines, List<string> newLines)
    {
        if(oldLines.Count != newLines.Count)
            return false;

        for(var i = 0; i < oldLines.Count; i++)
        {
            if(!WithoutEnding(oldLines[i]).SequenceEqual(WithoutEnding(newLines[i])))
                return false;
        }

        return true;
    }

    /// <summary>
    /// The rows of the comparison, in order: a line both texts have, a line only the old text has, or a line only the new text
    /// has. Of a changed run, the old lines come before the new ones.
    /// </summary>
    private static List<PatchRow> Compare(List<string> oldLines, List<string> newLines)
    {
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        var oldIds = IdsOf(oldLines, ids);
        var newIds = IdsOf(newLines, ids);
        var matchOfOld = FindMatches(oldIds, newIds);
        var matchedNew = new bool[newLines.Count];

        for(var i = 0; i < matchOfOld.Length; i++)
        {
            if(matchOfOld[i] >= 0)
                matchedNew[matchOfOld[i]] = true;
        }

        return Rows(new RowLines(oldLines, newLines), matchOfOld, matchedNew);
    }

    private static int[] IdsOf(List<string> lines, Dictionary<string, int> ids)
    {
        var found = new int[lines.Count];

        for(var i = 0; i < lines.Count; i++)
        {
            if(!ids.TryGetValue(lines[i], out var id))
            {
                id = ids.Count;
                ids.Add(lines[i], id);
            }

            found[i] = id;
        }

        return found;
    }

    /// <summary>
    /// The shortest edit between two lists of lines (Myers): for each old line, the new line it is kept as, or -1.
    /// </summary>
    private static int[] FindMatches(int[] oldIds, int[] newIds)
    {
        var oldCount = oldIds.Length;
        var newCount = newIds.Length;
        var most = oldCount + newCount;
        var offset = most + 1;
        var reach = new int[(2 * most) + 3];
        var trace = new List<int[]>();

        // i is how many lines are added or removed so far; reach[k] is how far the old text is read on diagonal k
        for(var i = 0; i <= most; i++)
        {
            var done = false;

            for(var k = -i; k <= i; k += 2)
            {
                var goesDown = k == -i || (k != i && reach[offset + k - 1] < reach[offset + k + 1]);
                var x = goesDown ? reach[offset + k + 1] : reach[offset + k - 1] + 1;
                var y = x - k;

                while(x < oldCount && y < newCount && oldIds[x] == newIds[y])
                {
                    x++;
                    y++;
                }

                reach[offset + k] = x;
                done = done || (x >= oldCount && y >= newCount);
            }

            trace.Add(SliceOf(reach, offset, i));

            if(done)
                break;
        }

        return Walk(oldIds, newIds, trace);
    }

    private static int[] SliceOf(int[] reach, int offset, int d)
    {
        var slice = new int[(2 * d) + 1];

        Array.Copy(reach, offset - d, slice, 0, slice.Length);

        return slice;
    }

    // walks the edit back from the end, keeping the lines both texts have
    private static int[] Walk(int[] oldIds, int[] newIds, List<int[]> trace)
    {
        var matchOfOld = new int[oldIds.Length];
        var x = oldIds.Length;
        var y = newIds.Length;

        Array.Fill(matchOfOld, -1);

        for(var d = trace.Count - 1; d > 0; d--)
        {
            var before = trace[d - 1];
            var k = x - y;
            var goesDown = k == -d || (k != d && before[k - 1 + d - 1] < before[k + 1 + d - 1]);
            var previousK = goesDown ? k + 1 : k - 1;
            var previousX = before[previousK + d - 1];
            var previousY = previousX - previousK;
            var startX = goesDown ? previousX : previousX + 1;

            while(x > startX)
            {
                x--;
                y--;
                matchOfOld[x] = y;
            }

            x = previousX;
            y = previousY;
        }

        while(x > 0 && y > 0)
        {
            x--;
            y--;
            matchOfOld[x] = y;
        }

        return matchOfOld;
    }

    private static List<PatchRow> Rows(RowLines lines, int[] matchOfOld, bool[] matchedNew)
    {
        var rows = new List<PatchRow>();
        var i = 0;
        var j = 0;

        while(i < lines.Old.Count || j < lines.New.Count)
        {
            if(i < lines.Old.Count && matchOfOld[i] < 0)
            {
                rows.Add(new PatchRow('-', lines.Old[i], i, j));
                i++;
            }
            else if(j < lines.New.Count && !matchedNew[j])
            {
                rows.Add(new PatchRow('+', lines.New[j], i, j));
                j++;
            }
            else
            {
                rows.Add(new PatchRow(' ', lines.Old[i], i, j));
                i++;
                j++;
            }
        }

        return rows;
    }

    private static int FirstChange(List<PatchRow> rows, int from)
    {
        for(var i = from; i < rows.Count; i++)
        {
            if(rows[i].Mark != ' ')
                return i;
        }

        return -1;
    }

    // changes with at most twice the context between them share one hunk
    private static int LastChangeOfHunk(List<PatchRow> rows, int first)
    {
        var last = first;
        var unchanged = 0;

        for(var i = first + 1; i < rows.Count; i++)
        {
            if(rows[i].Mark == ' ')
            {
                unchanged++;
                continue;
            }

            if(unchanged > 2 * ContextLines)
                break;

            last = i;
            unchanged = 0;
        }

        return last;
    }

    private static void AppendHunk(StringBuilder patch, List<PatchRow> rows, HunkRange range)
    {
        var oldSide = new HunkSide(rows[range.First].OldBefore);
        var newSide = new HunkSide(rows[range.First].NewBefore);

        for(var i = range.First; i <= range.Last; i++)
        {
            if(rows[i].Mark != '+')
                oldSide.Count++;

            if(rows[i].Mark != '-')
                newSide.Count++;
        }

        patch.Append("@@ -").Append(oldSide.Text()).Append(" +").Append(newSide.Text()).Append(" @@\n");

        for(var i = range.First; i <= range.Last; i++)
        {
            patch.Append(rows[i].Mark).Append(WithoutEnding(rows[i].Text)).Append('\n');

            if(!rows[i].Text.EndsWith('\n'))
                patch.Append(NoNewlineMark).Append('\n');
        }
    }

    /// <summary>The lines of the two texts, each with its ending.</summary>
    private sealed class RowLines
    {
        public RowLines(List<string> oldLines, List<string> newLines)
        {
            Old = oldLines;
            New = newLines;
        }

        public List<string> Old { get; }

        public List<string> New { get; }
    }

    /// <summary>One line of the comparison: its mark, its text, and how many lines of each text come before it.</summary>
    private sealed class PatchRow
    {
        public PatchRow(char mark, string text, int oldBefore, int newBefore)
        {
            Mark = mark;
            Text = text;
            OldBefore = oldBefore;
            NewBefore = newBefore;
        }

        public char Mark { get; }

        public string Text { get; }

        public int OldBefore { get; }

        public int NewBefore { get; }
    }

    /// <summary>The first and the last row of a hunk.</summary>
    private sealed class HunkRange
    {
        public HunkRange(int first, int last)
        {
            First = first;
            Last = last;
        }

        public int First { get; }

        public int Last { get; }
    }

    /// <summary>One side of a hunk header: where it starts and how many lines it has. With no line, it starts at the line before.</summary>
    private sealed class HunkSide
    {
        private readonly int _before;

        public HunkSide(int before)
        {
            _before = before;
        }

        public int Count { get; set; }

        public string Text()
        {
            if(Count == 0)
                return string.Create(CultureInfo.InvariantCulture, $"{_before},0");

            if(Count == 1)
                return (_before + 1).ToString(CultureInfo.InvariantCulture);

            return string.Create(CultureInfo.InvariantCulture, $"{_before + 1},{Count}");
        }
    }
}