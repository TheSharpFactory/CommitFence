using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The fixture of the unstaged review page's layout: the two widths, the three files, the repository's rules and the results a run gives.
/// </summary>
internal static class UnstagedLayoutSamples
{
    public static double WideWindow { get; } = 1500;

    public static double NarrowWindow { get; } = 760;

    public static string Invoice { get; } = "src/Billing/Invoice.cs";

    public static string Refund { get; } = "src/Billing/Refund.cs";

    public static string Ledger { get; } = "src/Billing/Ledger.cs";

    /// <summary>
    /// The exact reason the review gives a file that changed while it was read (UnstagedFileReview.ChangedWhileRead).
    /// </summary>
    private static string ChangedWhileRead { get; } = "not judged: it changed while the review read it; review again";

    /// <summary>
    /// What the page says to do about that file: the reason after its prefix, as a sentence.
    /// </summary>
    public static string RecoverySentence { get; } = "It changed while the review read it; review again.";

    public static string ScopeMessage { get; } = "git status ended with code 128";

    public static string NothingUnstagedLead { get; } = "Git found no unstaged source changes eligible for review. Deleted files and mode-only changes have no code to check; ignored files and files Git is told to skip (assume-unchanged, skip-worktree) are not looked at.";

    /// <summary>
    /// TEAM010 and TEAM012 as the repository's commitfence.json defines them, and CR15-2 as team/commitfence.json does.
    /// </summary>
    public static string RepositoryRules { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "TEAM010",
                    "language": "csharp",
                    "for": "if-statement",
                    "severity": "block",
                    "title": "No braces around a single-line if that stands alone",
                    "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true, "hasElse": false, "isElseIf": false },
                    "require": { "braces": false }
                },
                {
                    "id": "TEAM012",
                    "language": "csharp",
                    "for": "usage",
                    "severity": "block",
                    "title": "Use IClock, not DateTime.Now",
                    "where": { "target": "System.DateTime.Now" },
                    "forbid": true,
                    "why": "Code that reads the clock directly cannot be given another time in a check."
                },
                {
                    "id": "CR15-2",
                    "language": "csharp",
                    "for": "usage",
                    "severity": "warn",
                    "title": "Rule 15: check this LINQ call passes no lambda; write a plain loop if it does",
                    "where": {
                        "target": [
                            "System.Linq.Enumerable.Any<TSource>", "System.Linq.Enumerable.First<TSource>", "System.Linq.Enumerable.FirstOrDefault<TSource>",
                            "System.Linq.Enumerable.Last<TSource>", "System.Linq.Enumerable.LastOrDefault<TSource>", "System.Linq.Enumerable.Single<TSource>",
                            "System.Linq.Enumerable.SingleOrDefault<TSource>", "System.Linq.Enumerable.Count<TSource>", "System.Linq.Enumerable.LongCount<TSource>",
                            "System.Linq.Enumerable.Min<TSource>", "System.Linq.Enumerable.Max<TSource>"
                        ]
                    },
                    "forbid": true,
                    "why": "These LINQ methods are written the same way with and without a lambda, so CommitFence cannot tell which one is used."
                }
            ]
        }
        """;

    /// <summary>
    /// A moment of the day of the fixture by the clock of this machine, so the page shows it as written.
    /// </summary>
    public static DateTimeOffset LocalTime(int hour, int minute)
    {
        var local = new DateTime(2026, 12, 10, hour, minute, 0, DateTimeKind.Unspecified);

        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }

    /// <summary>
    /// The fixture: Invoice new to git with TEAM010 at line 88, Refund with TEAM012 at line 41 and CR15-2 at line 57, and Ledger not
    /// judged because it changed while it was read. Each message is its rule's title, as the engine makes it for a rule with none.
    /// </summary>
    public static ReviewResult Blocked()
    {
        var findings = new List<Finding>
        {
            Samples.Finding(new FindingSample { File = Invoice, Line = 88, RuleId = "TEAM010", Severity = Severity.Block, Message = "No braces around a single-line if that stands alone" }),
            Samples.Finding(new FindingSample { File = Refund, Line = 41, RuleId = "TEAM012", Severity = Severity.Block, Message = "Use IClock, not DateTime.Now" }),
            Samples.Finding(new FindingSample { File = Refund, Line = 57, RuleId = "CR15-2", Severity = Severity.Warn, Message = "Rule 15: check this LINQ call passes no lambda; write a plain loop if it does" })
        };
        var coverage = new List<Coverage> { Samples.Reviewed(Invoice), Samples.Reviewed(Refund), Samples.NotReviewed(Ledger, ChangedWhileRead) };
        var added = new HashSet<string>(StringComparer.Ordinal) { Invoice };

        return Unstaged(ReviewOutcome.Blocked, findings, coverage, added);
    }

    /// <summary>
    /// An incomplete run: the unstaged changes could not be read once (the scope), and Ledger changed while it was read.
    /// </summary>
    public static ReviewResult IncompleteWithScope()
    {
        var coverage = new List<Coverage> { Coverage.ForReviewScope("the unstaged changes could not be read: " + ScopeMessage), Samples.NotReviewed(Ledger, ChangedWhileRead) };

        return Unstaged(ReviewOutcome.Incomplete, new List<Finding>(), coverage, new HashSet<string>(StringComparer.Ordinal));
    }

    public static ReviewResult Empty()
    {
        return Unstaged(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>(), new HashSet<string>(StringComparer.Ordinal));
    }

    private static ReviewResult Unstaged(ReviewOutcome outcome, List<Finding> findings, List<Coverage> coverage, HashSet<string> added)
    {
        return new ReviewResult
        {
            Outcome = outcome,
            Findings = findings,
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(0.8),
            Scope = ScopeKind.Unstaged,
            AddedPaths = added.ToFrozenSet(StringComparer.Ordinal)
        };
    }

    public static ReviewResult WithScope(ReviewResult result, ScopeKind scope)
    {
        return new ReviewResult
        {
            Outcome = result.Outcome,
            Findings = result.Findings,
            Coverage = result.Coverage,
            Skipped = result.Skipped,
            Summary = result.Summary,
            Duration = result.Duration,
            Scope = scope,
            AddedPaths = result.AddedPaths
        };
    }
}