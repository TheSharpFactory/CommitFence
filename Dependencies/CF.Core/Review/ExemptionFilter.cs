using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>Applies well-formed allow comments to findings that reach this review.</summary>
internal sealed class ExemptionFilter
{
    private static string MissingReasonRule { get; } = "ALLOW001";
    private readonly Dictionary<string, IReadOnlyList<SourceExemption>> _byPath = new Dictionary<string, IReadOnlyList<SourceExemption>>(StringComparer.Ordinal);

    public IEnumerable<Finding> Remember(ILanguage language, CodeFile file, IReadOnlyList<LineRange> changedLines)
    {
        var comments = Read(language, file);

        _byPath[file.Path] = comments;
        return MissingReasons(language, file, changedLines, comments);
    }

    private static IEnumerable<Finding> MissingReasons(ILanguage language, CodeFile file, IReadOnlyList<LineRange> changedLines, IReadOnlyList<SourceExemption> comments)
    {
        foreach(var comment in comments)
        {
            if(comment.Reason != null || (changedLines != null && !TouchesComment(changedLines, comment.Line)))
                continue;

            yield return new Finding
            {
                RuleId = MissingReasonRule,
                Source = FindingSource.Exemption,
                Severity = Severity.Block,
                Language = language.Id,
                File = file.Path,
                Line = comment.Line,
                Column = comment.Column,
                Message = "An exemption needs a reason"
            };
        }
    }

    private static bool TouchesComment(IReadOnlyList<LineRange> changedLines, int line)
    {
        foreach(var range in changedLines)
        {
            if(range.Touches(line, line))
                return true;
        }

        return false;
    }

    public ExemptedFinding Match(Finding finding, Func<Finding, IReadOnlyList<SourceExemption>> readSource)
    {
        var path = finding.File;

        if(finding.IsCompileError || finding.Source == FindingSource.Exemption || path == null || !finding.Line.HasValue)
            return null;

        if(!_byPath.TryGetValue(path, out var comments))
        {
            comments = readSource == null ? null : readSource(finding);

            if(comments == null)
                comments = Array.Empty<SourceExemption>();

            _byPath.Add(path, comments);
        }

        var line = finding.Line.Value;

        for(var i = comments.Count - 1; i >= 0; i--)
        {
            var comment = comments[i];

            if(Covers(comment, finding.RuleId, line))
                return new ExemptedFinding(finding, comment.Line, comment.Reason);
        }

        return null;
    }

    private static bool Covers(SourceExemption comment, string ruleId, int line)
    {
        return comment.Reason != null && string.CompareOrdinal(comment.RuleId, ruleId) == 0
            && (comment.Line == line || (comment.CommentOnlyLine && comment.Line + 1 == line));
    }

    /// <summary>
    /// The lines of a file that the allow comments set aside for one rule: the lines a review would not report the rule on.
    /// </summary>
    /// <param name="comments">The allow comments of the file, as <see cref="Read" /> gives them.</param>
    /// <param name="ruleId">The rule.</param>
    /// <returns>The lines, counted from 1, in the order of the comments.</returns>
    public static IReadOnlyList<int> LinesSetAside(IReadOnlyList<SourceExemption> comments, string ruleId)
    {
        var lines = new List<int>();

        foreach(var comment in comments)
        {
            if(Covers(comment, ruleId, comment.Line))
                lines.Add(comment.Line);

            if(Covers(comment, ruleId, comment.Line + 1))
                lines.Add(comment.Line + 1);
        }

        return lines;
    }

    public void Clear()
    {
        _byPath.Clear();
    }

    public static IReadOnlyList<SourceExemption> Read(ILanguage language, CodeFile file)
    {
        var comments = new List<SourceExemption>();

        if(!file.Content.Contains(AllowComment.Marker, StringComparison.Ordinal))
            return comments;

        foreach(var exemption in language.ReadExemptions(file))
        {
            if(exemption.Form == ExemptionForm.AllowComment)
                comments.Add(exemption);
        }

        return comments;
    }
}