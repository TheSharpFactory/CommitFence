using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Findings;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// Everything a review found and everything it could and could not cover.
/// </summary>
public sealed class ReviewResult
{
    /// <summary>
    /// Creates a result.
    /// </summary>
    public ReviewResult(
        ReviewOutcome outcome,
        IReadOnlyList<Finding> findings,
        IReadOnlyList<Coverage> coverage,
        IReadOnlyList<string> skipped,
        string summary,
        TimeSpan duration)
        : this(outcome, findings, coverage, skipped, summary, duration, new Dictionary<string, string>(StringComparer.Ordinal))
    {
    }

    /// <summary>
    /// Creates a result that also holds the text of the files that have findings.
    /// </summary>
    public ReviewResult(
        ReviewOutcome outcome,
        IReadOnlyList<Finding> findings,
        IReadOnlyList<Coverage> coverage,
        IReadOnlyList<string> skipped,
        string summary,
        TimeSpan duration,
        IReadOnlyDictionary<string, string> sources)
    {
        Outcome = outcome;
        Findings = findings;
        Coverage = coverage;
        Skipped = skipped;
        Summary = summary;
        Duration = duration;
        Sources = sources;
    }

    /// <summary>
    /// How the review ended.
    /// </summary>
    public ReviewOutcome Outcome { get; }

    /// <summary>
    /// What was found.
    /// </summary>
    public IReadOnlyList<Finding> Findings { get; }

    /// <summary>
    /// The tree the review read, when it reviewed exactly one change; empty otherwise. With <see cref="BaseTreeReviewed" /> it
    /// tells which state of the repository the findings are about.
    /// </summary>
    public string TreeReviewed { get; init; } = string.Empty;

    /// <summary>The tree that <see cref="TreeReviewed" /> was compared with; empty when the review read no single change.</summary>
    public string BaseTreeReviewed { get; init; } = string.Empty;

    /// <summary>
    /// The full id of the commit a review was about, resolved once when the review took its snapshot: the commit the staged
    /// changes or a folder were read against, the head of a range, the tip of a pushed ref. Empty when the review read more
    /// than one change or the repository has no commit.
    /// </summary>
    public string CommitReviewed { get; init; } = string.Empty;

    /// <summary>
    /// The address of the remote the repository is hosted at, without credentials and never a local path, so that a report can
    /// name where the reviewed commit lives; empty when the repository has no such remote.
    /// </summary>
    public string RemoteAddress { get; init; } = string.Empty;

    /// <summary>The repository of the reviewed trees, when the review used git.</summary>
    public RepositoryLocation Repository { get; internal init; }

    internal IReadOnlyDictionary<Finding, IReadOnlyList<string>> FindingTrees { get; init; } = new Dictionary<Finding, IReadOnlyList<string>>();

    /// <summary>All distinct trees where the review reported this finding.</summary>
    public IReadOnlyList<string> TreesOf(Finding finding)
    {
        return FindingTrees.GetValueOrDefault(finding) ?? Array.Empty<string>();
    }

    /// <summary>The tree a finding was produced from, when the review reported it in just one tree.</summary>
    public string TreeOf(Finding finding)
    {
        var trees = TreesOf(finding);

        return trees.Count == 1 ? trees[0] : null;
    }

    internal IReadOnlyDictionary<Finding, ReviewedRule> ReviewedRules { get; set; } = new Dictionary<Finding, ReviewedRule>();

    internal IReadOnlyDictionary<Finding, string> ReportedTrees { get; init; } = new Dictionary<Finding, string>();

    internal IReadOnlyDictionary<SourceKey, string> ReviewedSources { get; init; } = new Dictionary<SourceKey, string>();

    /// <summary>Gets the definition used for this finding, when one was available.</summary>
    public ReviewedRule RuleOf(Finding finding)
    {
        return ReviewedRules.GetValueOrDefault(finding);
    }

    /// <summary>Gets the source from the tree that supplied this finding.</summary>
    /// <param name="finding">A finding of this review.</param>
    /// <returns>The text of the finding's file as the review read it; null when the finding names no file.</returns>
    public string SourceOf(Finding finding)
    {
        if(finding.File == null)
            return null;

        if(ReportedTrees.TryGetValue(finding, out var tree))
            return ReviewedSources.GetValueOrDefault(new SourceKey(tree, finding.File));

        return Sources.GetValueOrDefault(finding.File);
    }

    /// <summary>Findings set aside by allow comments, with the comments' lines and reasons.</summary>
    public IReadOnlyList<ExemptedFinding> ExemptedFindings { get; init; } = Array.Empty<ExemptedFinding>();

    /// <summary>The completed judgment of layer directions, when the review judged them.</summary>
    public StructureJudgment StructureJudgment { get; internal init; }

    /// <summary>
    /// What was covered.
    /// </summary>
    public IReadOnlyList<Coverage> Coverage { get; }

    /// <summary>
    /// What was left out, one plain sentence each, such as a rule that was not run.
    /// </summary>
    public IReadOnlyList<string> Skipped { get; }

    /// <summary>Whether the review intentionally omitted the checks that require a build.</summary>
    public bool IsQuick { get; internal init; }

    /// <summary>
    /// A short account of the review.
    /// </summary>
    public string Summary { get; }

    /// <summary>
    /// What the review noticed about the shared rule files it read, one plain sentence each: which files, and an on/off
    /// entry for a rule no shared file has. The plain report says them before any finding. Empty when the review read none.
    /// </summary>
    public IReadOnlyList<string> SharedRuleNotes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// The summary without <see cref="SharedRuleNotes" />, for a report that has already said them; nothing when the result
    /// was not made by a review run, and then the summary is the whole account.
    /// </summary>
    public string SummaryAfterSharedNotes { get; init; }

    /// <summary>
    /// How long the review took.
    /// </summary>
    public TimeSpan Duration { get; }

    /// <summary>
    /// Source text supplied by path for a result constructed without tree data. Use <see cref="SourceOf" /> for a finding.
    /// </summary>
    public IReadOnlyDictionary<string, string> Sources { get; }

    /// <summary>
    /// Whether the working folder held changes that were not committed when a folder was reviewed: they are not part of the review.
    /// </summary>
    public bool LeavesOutUncommittedWork { get; init; }

    /// <summary>
    /// How many findings each rule has, the rule with the most first and rules with as many by identifier.
    /// </summary>
    public IReadOnlyList<RuleCount> CountByRule()
    {
        return Findings.GroupBy(finding => finding.RuleId, StringComparer.Ordinal)
            .Select(group => new RuleCount(group.Key, group.Count()))
            .OrderByDescending(count => count.Count)
            .ThenBy(count => count.RuleId, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// The exit code that goes with the outcome.
    /// </summary>
    public ExitCode ExitCode
    {
        get { return Outcome.ToExitCode(); }
    }
}