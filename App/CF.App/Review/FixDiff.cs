using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Findings;
using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>Lines of a complete git patch, with syntax colour and the changed characters marked.</summary>
internal sealed class FixDiff
{
    private readonly Finding _finding;
    private readonly IEnumerable<Finding> _fileFindings;
    private readonly bool _isFolderReview;
    private readonly List<FixDiffLine> _rows = new List<FixDiffLine>();
    private readonly List<FixDiffLine> _removed = new List<FixDiffLine>();
    private readonly List<FixDiffLine> _added = new List<FixDiffLine>();

    private FixDiff(Finding finding, IEnumerable<Finding> fileFindings, bool isFolderReview)
    {
        _finding = finding;
        _fileFindings = fileFindings;
        _isFolderReview = isFolderReview;
    }

    public static IReadOnlyList<FixDiffLine> Read(Fix fix, Finding finding, IEnumerable<Finding> fileFindings, bool isFolderReview)
    {
        var diff = new FixDiff(finding, fileFindings, isFolderReview);

        return diff.ReadPatch(fix);
    }

    private List<FixDiffLine> ReadPatch(Fix fix)
    {
        var before = new FixDiffSource(fix.Before);
        var after = new FixDiffSource(fix.After);
        var oldLine = 0;
        var newLine = 0;
        var inHunk = false;
        var patch = fix.Patch.AsSpan();
        Span<Range> ranges = stackalloc Range[4];

        foreach(var segment in patch.Split('\n'))
        {
            var line = patch.Slice(segment.Start.Value, segment.End.Value - segment.Start.Value);

            if(line.StartsWith("@@ ", StringComparison.Ordinal))
            {
                FinishPlace(oldLine);
                var count = line.Split(ranges, ' ');

                oldLine = FirstLine(HunkRange(line, ranges.Slice(0, count), 1));
                newLine = FirstLine(HunkRange(line, ranges.Slice(0, count), 2));
                inHunk = true;
                continue;
            }

            if(!inHunk || line.IsEmpty)
                continue;

            if(line[0] == ' ')
            {
                FinishPlace(oldLine);
                _rows.Add(after.Row(oldLine++, newLine++));
            }
            else if(line[0] == '-')
            {
                var deletion = before.Row(oldLine++, null);

                _removed.Add(deletion);
                _rows.Add(deletion);
            }
            else if(line[0] == '+')
            {
                var insertion = after.Row(null, newLine++);

                _added.Add(insertion);
                _rows.Add(insertion);
            }
        }

        FinishPlace(oldLine);

        return _rows;
    }

    private static ReadOnlySpan<char> HunkRange(ReadOnlySpan<char> line, ReadOnlySpan<Range> ranges, int index)
    {
        var range = ranges[index];

        return line.Slice(range.Start.Value, range.End.Value - range.Start.Value);
    }

    private void FinishPlace(int nextOldLine)
    {
        if(_removed.Count > 0)
        {
            var firstChanged = _rows[_rows.Count - _removed.Count - _added.Count];

            firstChanged.PlaceLabel = PlaceLabel(_removed[0].OldLine.Value, _removed[_removed.Count - 1].OldLine.Value);
        }
        else if(_added.Count > 0)
        {
            // a place that only adds lines sits between two lines of the old text: a finding at either one is its finding
            var firstChanged = _rows[_rows.Count - _added.Count];

            firstChanged.PlaceLabel = PlaceLabel(Math.Max(1, nextOldLine - 1), nextOldLine);
        }

        MarkChanges(_removed, _added);
    }

    private string PlaceLabel(int first, int last)
    {
        if(ContainsLine(_finding, first, last))
            return "This finding";

        foreach(var other in _fileFindings)
        {
            if(!ContainsLine(other, first, last))
                continue;

            var effect = FindingViewModel.ReviewEffectWord(other.Severity, _isFolderReview);

            return string.Create(CultureInfo.InvariantCulture, $"Also line {other.Line}, {effect}");
        }

        return string.Empty;
    }

    private static bool ContainsLine(Finding candidate, int first, int last)
    {
        return candidate.Line.HasValue && candidate.Line.Value >= first && candidate.Line.Value <= last;
    }

    private static int FirstLine(ReadOnlySpan<char> range)
    {
        var comma = range.IndexOf(',');
        var end = comma < 0 ? range.Length : comma;

        return int.Parse(range.Slice(1, end - 1), CultureInfo.InvariantCulture);
    }

    private static void MarkChanges(List<FixDiffLine> removed, List<FixDiffLine> added)
    {
        for(var i = 0; i < Math.Max(removed.Count, added.Count); i++)
        {
            var old = i < removed.Count ? removed[i] : null;
            var updated = i < added.Count ? added[i] : null;

            if(old == null || updated == null)
            {
                MarkLine(old == null ? updated : old);
                continue;
            }

            var before = old.Text;
            var after = updated.Text;
            var prefix = before.AsSpan().CommonPrefixLength(after);
            var suffix = CommonSuffix(before.AsSpan(prefix), after.AsSpan(prefix));

            old.Mark(prefix, before.Length - prefix - suffix);
            updated.Mark(prefix, after.Length - prefix - suffix);
        }

        removed.Clear();
        added.Clear();
    }

    private static void MarkLine(FixDiffLine line)
    {
        var text = line.Text.AsSpan();
        var content = text.TrimStart();

        if(content.IsEmpty)
        {
            line.Mark(0, text.Length);
        }
        else
        {
            line.Mark(text.Length - content.Length, content.Length);
        }
    }

    private static int CommonSuffix(ReadOnlySpan<char> before, ReadOnlySpan<char> after)
    {
        var count = 0;

        while(count < before.Length && count < after.Length && before[before.Length - 1 - count] == after[after.Length - 1 - count])
            count++;

        return count;
    }
}