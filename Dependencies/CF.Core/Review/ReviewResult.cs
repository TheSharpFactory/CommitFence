using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// Everything a review found and everything it could and could not cover.
/// </summary>
public sealed class ReviewResult
{
    /// <summary>
    /// How the review ended.
    /// </summary>
    public ReviewOutcome Outcome { get; init; }

    /// <summary>
    /// What was found.
    /// </summary>
    public IReadOnlyList<Finding> Findings { get; init; }

    /// <summary>
    /// What the review was asked to look at, so that a report can say it; null for a review of named files, and for a result
    /// whose maker did not say.
    /// </summary>
    public ScopeKind? Scope { get; init; }

    /// <summary>
    /// Whether the review judged what the working folder changed and is not staged: then no commit or tree of git holds what
    /// it read, and <see cref="TreeReviewed" />, <see cref="BaseTreeReviewed" /> and <see cref="CommitReviewed" /> are empty.
    /// </summary>
    public bool ReviewedWorkingCopy
    {
        get { return Scope.HasValue && Scope.Value == ScopeKind.Unstaged; }
    }

    /// <summary>
    /// The paths a review of unstaged changes recorded as added, relative to the top of the repository, compared ordinally;
    /// empty for every other review and for a result made without a run. Fixed when the result is made.
    /// </summary>
    internal FrozenSet<string> AddedPaths { get; init; } = FrozenSet<string>.Empty;

    /// <summary>
    /// Whether the review's confirmed discovery found this file added: a file git does not track, or an intent-to-add entry.
    /// Always false for a review that was not of unstaged changes.
    /// </summary>
    /// <param name="path">A file's path relative to the top of the repository, with forward slashes, compared ordinally.</param>
    /// <returns>True when the path was recorded as added; false otherwise, and for no path.</returns>
    public bool IsAddedFile(string path)
    {
        if(path == null)
            return false;

        return AddedPaths.Contains(path);
    }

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
    /// <param name="finding">A finding of this review.</param>
    /// <returns>The trees that reported the finding, or an empty list when no tree was recorded.</returns>
    public IReadOnlyList<string> TreesOf(Finding finding)
    {
        var trees = FindingTrees.GetValueOrDefault(finding);

        return trees == null ? Array.Empty<string>() : trees;
    }

    /// <summary>The tree a finding was produced from, when the review reported it in just one tree.</summary>
    /// <param name="finding">A finding of this review.</param>
    /// <returns>The tree identifier, or null when the finding was not reported in exactly one tree.</returns>
    public string TreeOf(Finding finding)
    {
        var trees = TreesOf(finding);

        return trees.Count == 1 ? trees[0] : null;
    }

    internal IReadOnlyDictionary<Finding, ReviewedRule> ReviewedRules { get; set; } = new Dictionary<Finding, ReviewedRule>();

    internal IReadOnlyDictionary<Finding, string> ReportedTrees { get; init; } = new Dictionary<Finding, string>();

    internal IReadOnlyDictionary<SourceKey, string> ReviewedSources { get; init; } = new Dictionary<SourceKey, string>();

    /// <summary>Gets the definition used for this finding, when one was available.</summary>
    /// <param name="finding">A finding of this review.</param>
    /// <returns>The rule definition used for the finding, or null when unavailable.</returns>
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
    public IReadOnlyList<Coverage> Coverage { get; init; }

    /// <summary>
    /// What was left out, one plain sentence each, such as a rule that was not run.
    /// </summary>
    public IReadOnlyList<string> Skipped { get; init; }

    /// <summary>Whether the person or the hook asked for a quick review.</summary>
    public bool IsQuick { get; internal init; }

    /// <summary>
    /// A short account of the review.
    /// </summary>
    public string Summary { get; init; }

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
    public TimeSpan Duration { get; init; }

    /// <summary>
    /// Source text supplied by path for a result constructed without tree data. Use <see cref="SourceOf" /> for a finding.
    /// </summary>
    public IReadOnlyDictionary<string, string> Sources { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// How many findings each rule has, the rule with the most first and rules with as many by identifier.
    /// </summary>
    /// <returns>The count per rule, highest first, with ties ordered by rule identifier.</returns>
    public IReadOnlyList<RuleCount> CountByRule()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var ruleIds = new List<string>();
        var missingIdCount = 0;

        foreach(var finding in Findings)
        {
            var ruleId = finding.RuleId;

            if(ruleId == null)
            {
                missingIdCount++;
                continue;
            }

            if(!counts.TryGetValue(ruleId, out var count))
                ruleIds.Add(ruleId);

            counts[ruleId] = count + 1;
        }

        var result = new List<RuleCount>();

        foreach(var ruleId in ruleIds)
        {
            result.Add(new RuleCount(ruleId, counts[ruleId]));
        }

        if(missingIdCount > 0)
            result.Add(new RuleCount(null, missingIdCount));

        StableSort.Sort(result, CompareRuleCounts);

        return result;
    }

    private static int CompareRuleCounts(RuleCount left, RuleCount right)
    {
        var byCount = right.Count.CompareTo(left.Count);

        if(byCount != 0)
            return byCount;

        return string.CompareOrdinal(left.RuleId, right.RuleId);
    }

    /// <summary>
    /// The exit code that goes with the outcome.
    /// </summary>
    public ExitCode ExitCode
    {
        get { return Outcome.ToExitCode(); }
    }
}