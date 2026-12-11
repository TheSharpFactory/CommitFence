using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// Writes a review result as a SARIF 2.1.0 log, the standard that build servers and code hosts read to show findings on
/// the lines they are about. One run holds the findings as results, the findings set aside by allow comments as accepted
/// suppressions, and, in namespaced properties, the verdict and what was covered. A review of the unstaged changes is
/// marked as such and names no commit, tree or revision: what it read is the working folder on disk.
/// </summary>
internal sealed class SarifReporter
{
    private static string Schema { get; } = "https://json.schemastore.org/sarif-2.1.0.json";
    private static string SourceRoot { get; } = "%SRCROOT%";
    private static string UnstagedScope { get; } = "unstaged";

    private readonly TextWriter _output;
    private readonly string _version;
    private readonly SarifPaths _paths;
    private readonly bool _namesRevision;

    /// <param name="output">Where the log is written.</param>
    /// <param name="version">The version of the program that reviewed.</param>
    /// <param name="paths">What the log may say about places.</param>
    /// <param name="namesRevision">Whether the review was of a push or a range, whose head commit is the revision a code host
    /// must associate the upload with.</param>
    public SarifReporter(TextWriter output, string version, SarifPaths paths, bool namesRevision = false)
    {
        _output = output;
        _version = version;
        _paths = paths;
        _namesRevision = namesRevision;
    }

    public void Write(ReviewResult result)
    {
        var all = CollectEntries(result);
        var rules = CollectRuleIds(all);
        var run = new SarifRun
        {
            Tool = new SarifTool(new SarifDriver("CommitFence", _version, DescribeRules(result, all, rules))),
            Invocations = new SarifInvocation[] { CreateInvocation(result) },
            Results = CreateResults(all, rules),
            Properties = CreateProperties(result),
            VersionControlProvenance = CreateProvenance(result)
        };

        var json = JsonSerializer.Serialize(new SarifLog(Schema, "2.1.0", new SarifRun[] { run }), SarifJsonContext.Default.SarifLog);

        _output.Write(json.Replace("\n", Environment.NewLine, StringComparison.Ordinal) + Environment.NewLine);
    }

    /// <summary>
    /// The findings of the review, then the findings that allow comments set aside, each in its own order.
    /// </summary>
    private static List<SarifEntry> CollectEntries(ReviewResult result)
    {
        var all = new List<SarifEntry>();

        foreach(var finding in result.Findings)
        {
            all.Add(new SarifEntry(finding, null));
        }

        foreach(var exempted in result.ExemptedFindings)
        {
            all.Add(new SarifEntry(exempted.Finding, exempted));
        }

        return all;
    }

    private static List<string> CollectRuleIds(List<SarifEntry> all)
    {
        var rules = new List<string>();

        foreach(var entry in all)
        {
            if(!rules.Contains(entry.Finding.RuleId))
                rules.Add(entry.Finding.RuleId);
        }

        return rules;
    }

    private SarifRule DescribeRule(ReviewResult result, Finding finding)
    {
        var title = TitleOf(result.RuleOf(finding), finding);

        return new SarifRule(finding.RuleId, new SarifText(_paths.CleanAuthored(title)), new SarifRuleProperties(SourceOf(finding.Source)));
    }

    /// <summary>
    /// The title of the rule the review used: the team's, else the one the file gave, else the rule's identifier.
    /// </summary>
    private static string TitleOf(ReviewedRule reviewed, Finding finding)
    {
        if(reviewed != null && reviewed.Team != null && reviewed.Team.Title != null)
            return reviewed.Team.Title;

        if(reviewed != null && reviewed.File != null && reviewed.File.Title != null)
            return reviewed.File.Title;

        return finding.RuleId;
    }

    private static string SourceOf(FindingSource source)
    {
        switch(source)
        {
            case FindingSource.Compiler:
                return "compiler";
            case FindingSource.EditorConfig:
                return ".editorconfig";
            case FindingSource.StructureRule:
                return "structure";
            case FindingSource.Exemption:
                return "exemption";
            default:
                return "team";
        }
    }

    private SarifResult CreateResult(Finding finding, ExemptedFinding exempted, int ruleIndex)
    {
        var level = finding.Severity == Severity.Block ? "error" : "warning";
        var location = CreateLocation(finding.File, finding.Line, finding.Column);
        var suppressions = exempted == null ? null : CreateSuppressions(finding, exempted);

        return new SarifResult
        {
            RuleId = finding.RuleId,
            RuleIndex = ruleIndex,
            Level = level,
            Message = new SarifText(CleanMessage(finding)),
            Locations = location == null ? null : new SarifLocation[] { location },
            Suppressions = suppressions
        };
    }

    // the build's own words may carry a path of the machine it ran on; a rule's message is the team's
    private string CleanMessage(Finding finding)
    {
        if(finding.Source == FindingSource.Compiler || finding.Source == FindingSource.EditorConfig)
            return _paths.Clean(finding.Message);

        return _paths.CleanAuthored(finding.Message);
    }

    // the suppression is told even when the place of its comment cannot be given
    private SarifSuppression[] CreateSuppressions(Finding finding, ExemptedFinding exempted)
    {
        var comment = CreateLocation(finding.File, exempted.CommentLine, null);

        return new SarifSuppression[] { new SarifSuppression("inSource", "accepted", _paths.CleanAuthored(exempted.Reason), comment) };
    }

    private static SarifLocation CreateLocation(string file, int? line, int? column)
    {
        var uri = file == null ? null : SarifPaths.RelativeUri(file);

        if(uri == null)
            return null;

        var region = (SarifRegion)null;

        if(line.HasValue && line.Value > 0)
            region = new SarifRegion(line.Value, column.HasValue && column.Value > 0 ? column : null);

        return new SarifLocation(new SarifPhysicalLocation(new SarifArtifactLocation(uri, SourceRoot), region));
    }

    private SarifInvocation CreateInvocation(ReviewResult result)
    {
        // what could not be covered is told whatever the verdict: a blocked review can be incomplete as well
        var notifications = new List<SarifNotification>();

        foreach(var entry in result.Coverage)
        {
            if(entry.Status != CoverageStatus.Reviewed)
                notifications.Add(CreateNotification(entry));
        }

        return new SarifInvocation(notifications.Count == 0, (int)result.ExitCode, notifications.Count == 0 ? null : notifications);
    }

    private SarifNotification CreateNotification(Coverage entry)
    {
        var level = entry.Status == CoverageStatus.Failed ? "error" : "warning";

        return new SarifNotification(level, new SarifText(_paths.Clean($"{entry.What}: {entry.Reason}")));
    }

    // the working folder on disk is no revision of the repository, so an upload of it is placed on none
    private SarifVersionControl[] CreateProvenance(ReviewResult result)
    {
        if(result.ReviewedWorkingCopy)
            return null;

        if(!_namesRevision || result.CommitReviewed.Length == 0 || result.RemoteAddress.Length == 0)
            return null;

        return new SarifVersionControl[] { new SarifVersionControl(result.RemoteAddress, result.CommitReviewed) };
    }

    private SarifRunProperties CreateProperties(ReviewResult result)
    {
        var notReviewed = new List<SarifCoverageEntry>();
        var reviewed = 0;

        foreach(var entry in result.Coverage)
        {
            if(entry.Status == CoverageStatus.Reviewed)
                reviewed++;

            if(entry.Status != CoverageStatus.Reviewed)
                notReviewed.Add(CreateEntry(entry));
        }

        var coverage = new SarifCoverage(reviewed, notReviewed);

        return new SarifRunProperties
        {
            Outcome = result.Outcome.ToString().ToLowerInvariant(),
            ExitCode = (int)result.ExitCode,
            Quick = result.IsQuick,
            Scope = result.ReviewedWorkingCopy ? UnstagedScope : null,
            Commit = RevisionOf(result, result.CommitReviewed),
            TreeReviewed = RevisionOf(result, result.TreeReviewed),
            BaseTreeReviewed = RevisionOf(result, result.BaseTreeReviewed),
            Summary = _paths.Clean(result.Summary),
            NotRun = CleanAll(result.Skipped),
            Coverage = coverage
        };
    }

    private SarifCoverageEntry CreateEntry(Coverage entry)
    {
        return new SarifCoverageEntry(_paths.Clean(entry.What), entry.Kind.ToString().ToLowerInvariant(), entry.Status.ToString().ToLowerInvariant(), _paths.Clean(entry.Reason));
    }

    // a commit or a tree is named only when git held what was reviewed: never for the working folder on disk
    private static string RevisionOf(ReviewResult result, string value)
    {
        if(result.ReviewedWorkingCopy || value.Length == 0)
            return null;

        return value;
    }

    private List<SarifRule> DescribeRules(ReviewResult result, List<SarifEntry> all, List<string> rules)
    {
        var described = new List<SarifRule>();

        foreach(var id in rules)
        {
            described.Add(DescribeRule(result, FirstFindingOf(all, id)));
        }

        return described;
    }

    private static Finding FirstFindingOf(List<SarifEntry> all, string ruleId)
    {
        foreach(var entry in all)
        {
            if(string.CompareOrdinal(entry.Finding.RuleId, ruleId) == 0)
                return entry.Finding;
        }

        return null;
    }

    private List<SarifResult> CreateResults(List<SarifEntry> all, List<string> rules)
    {
        var results = new List<SarifResult>();

        foreach(var entry in all)
        {
            results.Add(CreateResult(entry.Finding, entry.Exempted, rules.IndexOf(entry.Finding.RuleId)));
        }

        return results;
    }

    private List<string> CleanAll(IReadOnlyList<string> texts)
    {
        var cleaned = new List<string>();

        foreach(var text in texts)
        {
            cleaned.Add(_paths.Clean(text));
        }

        return cleaned;
    }
}