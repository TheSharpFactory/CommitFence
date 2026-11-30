using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Tests.Analysis.Support;

/// <summary>
/// A finding written as one line with what the tests compare: the rule, its severity, the place, the message and what the
/// finding reaches.
/// </summary>
internal static class FindingLines
{
    /// <summary>One line for the finding; the file is not part of it.</summary>
    public static string Describe(Finding finding)
    {
        return string.Join(
            " | ",
            finding.RuleId,
            finding.Severity.ToString(),
            finding.Line.Value.ToString(CultureInfo.InvariantCulture) + ":" + finding.Column.Value.ToString(CultureInfo.InvariantCulture),
            finding.Message,
            ReachOf(finding.Reach));
    }

    /// <summary>One line for each finding, sorted, so that two lists compare whatever order they were made in.</summary>
    public static IReadOnlyList<string> Sorted(IReadOnlyList<Finding> findings)
    {
        var lines = new List<string>(findings.Count);

        foreach(var finding in findings)
        {
            lines.Add(Describe(finding));
        }

        lines.Sort(StringComparer.Ordinal);

        return lines;
    }

    private static string ReachOf(ArtifactReach reach)
    {
        var text = SpanOf(reach.Own) + " whole=" + reach.IsWholeFile.ToString() + " documentation=" + SpanOf(reach.Documentation);

        foreach(var span in reach.DependsOn)
        {
            text += " depends=" + SpanOf(span);
        }

        return text;
    }

    private static string SpanOf(SourceSpan span)
    {
        if(span == null)
            return "none";

        return span.StartLine.ToString(CultureInfo.InvariantCulture) + ":" + span.StartColumn.ToString(CultureInfo.InvariantCulture) + "-" + span.EndLine.ToString(CultureInfo.InvariantCulture) + ":" + span.EndColumn.ToString(CultureInfo.InvariantCulture);
    }
}