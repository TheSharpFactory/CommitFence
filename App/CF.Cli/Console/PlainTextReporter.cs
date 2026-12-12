using System.Collections.Generic;
using System.IO;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// Writes a review result as plain text, without colour: one line for each finding, one for each file that could not be
/// reviewed, one for each rule that was not run, optionally a line that counts the findings
/// by rule, and a summary line. A review of the unstaged changes starts with a line that says so.
/// </summary>
/// <remarks>
/// A finding reads file(line,column): severity RULEID: message, so editors can jump to it.
/// </remarks>
internal sealed class PlainTextReporter
{
    /// <summary>
    /// The first line of a review of the unstaged changes: the source under review is the working copy.
    /// </summary>
    public static string UnstagedScopeLine { get; } = "Reviewing unstaged changes in the working folder.";

    private readonly TextWriter _output;
    private readonly bool _countByRule;

    public PlainTextReporter(TextWriter output, bool countByRule)
    {
        _output = output;
        _countByRule = countByRule;
    }

    public void Write(ReviewResult result)
    {
        if(result.ReviewedWorkingCopy)
            _output.WriteLine(UnstagedScopeLine);

        foreach(var note in result.SharedRuleNotes)
        {
            _output.WriteLine(note);
        }

        foreach(var finding in result.Findings)
        {
            _output.WriteLine(FormatFinding(finding));
        }

        foreach(var entry in result.Coverage)
        {
            var line = FormatCoverage(entry);

            if(line != null)
                _output.WriteLine(line);
        }

        foreach(var line in NotRunLines.Of(result))
        {
            _output.WriteLine(line);
        }

        if(_countByRule && result.Findings.Count > 0)
            _output.WriteLine("By rule: " + string.Join(", ", RuleCountWords(result)));

        // the shared-file notes were said first; a summary that was only those notes has nothing left to say
        if(result.SummaryAfterSharedNotes == null)
        {
            _output.WriteLine(result.Summary);
        }
        else if(result.SummaryAfterSharedNotes.Length > 0)
        {
            _output.WriteLine(result.SummaryAfterSharedNotes);
        }
    }

    private static List<string> RuleCountWords(ReviewResult result)
    {
        var words = new List<string>();

        foreach(var count in result.CountByRule())
        {
            words.Add($"{count.RuleId} {count.Count}");
        }

        return words;
    }

    private static string FormatCoverage(Coverage entry)
    {
        if(entry.Kind == CoverageKind.Rule)
            return null;

        return entry.Status == CoverageStatus.Reviewed ? null : $"{entry.What}: incomplete: {entry.Reason}";
    }

    private static string FormatFinding(Finding finding)
    {
        var where = finding.Project == null ? string.Empty : $" [{finding.Project}, {finding.TargetFramework}]";

        return $"{FormatLocation(finding)}: {FormatSeverity(finding.Severity)} {finding.RuleId}: {finding.Message}{where}";
    }

    private static string FormatLocation(Finding finding)
    {
        var file = finding.File == null ? "(no file)" : finding.File;

        if(!finding.Line.HasValue)
            return file;

        return $"{file}({finding.Line},{finding.Column})";
    }

    private static string FormatSeverity(Severity severity)
    {
        return severity == Severity.Block ? "error" : "warning";
    }
}