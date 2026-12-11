using System;
using System.Collections.Generic;
using CF.App.Rules.Page;

namespace CF.App.Review;

/// <summary>
/// What the verdict place shows for one state: the heading, the count pieces, the facts and, for the states that have no
/// badge, the lead line.
/// </summary>
internal sealed class VerdictViewModel
{
    private static readonly List<CountPieceViewModel> _noCounts = new List<CountPieceViewModel>();
    private static readonly List<FactViewModel> _noFacts = new List<FactViewModel>();

    /// <summary>
    /// The words of the second action in the head of an unstaged review that found nothing: it moves the choice to the staged
    /// changes and starts nothing.
    /// </summary>
    public static string StagedInsteadText { get; } = "Review staged changes instead";

    public VerdictViewModel(VerdictParts parts)
    {
        Kind = parts.Kind;
        Heading = parts.Heading;
        Lead = parts.Lead;
        Counts = parts.Counts;
        Facts = parts.Facts;
    }

    public VerdictKind Kind { get; }

    public string Heading { get; }

    public string Lead { get; }

    /// <summary>
    /// The second piece of the heading of a folder review: "in Billing".
    /// </summary>
    public string HeadingTail { get; init; } = string.Empty;

    /// <summary>
    /// Whether the line that says what the review leaves out (the changes that are not staged) stands under the facts.
    /// </summary>
    public bool LeavesOutUncommitted { get; init; }

    /// <summary>
    /// What that line says: which changes are not staged.
    /// </summary>
    public string LeavesOutText { get; init; } = string.Empty;

    /// <summary>
    /// Whether the bar of a running review, 320 by 4, stands in place of the facts. Its size is not known, so a piece moves along it:
    /// it says no fraction and no percentage.
    /// </summary>
    public bool ShowsWorkingBar { get; init; }

    /// <summary>
    /// A line of content under the lead of a block before a review: a fact, with the icon of a file.
    /// </summary>
    public string ContentLine { get; init; } = string.Empty;

    /// <summary>
    /// The words of the lead drawn in the code face, such as git add, which stand inside the lead; empty when there are none.
    /// </summary>
    public string LeadCode { get; init; } = string.Empty;

    /// <summary>
    /// What to do next, under the content line: "Stage what belongs in the next commit, then check again.".
    /// </summary>
    public string AfterLine { get; init; } = string.Empty;

    public bool HasAfterLine
    {
        get { return AfterLine.Length > 0; }
    }

    /// <summary>
    /// The files that are staged and not reviewed yet, as the ready block lists them (the first few).
    /// </summary>
    public IReadOnlyList<PathFileLine> StagedFiles { get; init; } = new List<PathFileLine>();

    /// <summary>
    /// "and 5 more" when the staged files are more than the block lists.
    /// </summary>
    public string MoreFiles { get; init; } = string.Empty;

    /// <summary>
    /// The files the list under the head names: the staged ones when files are staged, the changed ones when none is.
    /// </summary>
    public IReadOnlyList<ListedFile> FileRows { get; init; } = new List<ListedFile>();

    /// <summary>
    /// The label over that list.
    /// </summary>
    public string FileListHeading { get; init; } = string.Empty;

    public bool HasFileRows
    {
        get { return FileRows.Count > 0; }
    }

    /// <summary>
    /// A state before a review of the staged changes: it takes the head of a result, with its tile, its title and its one action.
    /// </summary>
    public bool ShowsResultHead
    {
        get
        {
            var staged = Kind == VerdictKind.StagedReady || Kind == VerdictKind.NothingStaged || Kind == VerdictKind.StagedUnreadable;

            return staged || IsUnstagedBlank;
        }
    }

    /// <summary>
    /// A state of the unstaged review with no finding to show: before its first run, or after a run that found no change to check.
    /// Its head is the result head, with the idle tile and the glyph of the unstaged changes.
    /// </summary>
    public bool IsUnstagedBlank
    {
        get { return Kind == VerdictKind.UnstagedReady || Kind == VerdictKind.NothingUnstaged; }
    }

    /// <summary>
    /// Any state that belongs to the unstaged review alone. An incomplete review of them is <see cref="VerdictKind.Incomplete" />,
    /// which the other kinds share.
    /// </summary>
    public bool IsUnstaged
    {
        get { return IsUnstagedBlank || IsUnstagedResult; }
    }

    /// <summary>
    /// The idle tile of a state before a review of the staged changes holds the glyph of the staged changes.
    /// </summary>
    public bool ShowsIdleStagedGlyph
    {
        get { return ShowsResultHead && !IsUnreadable && !IsUnstagedBlank; }
    }

    /// <summary>
    /// The idle tile of the unstaged review, before a run or after one that found nothing, holds the glyph of the unstaged changes.
    /// </summary>
    public bool ShowsIdleUnstagedGlyph
    {
        get { return IsUnstagedBlank; }
    }

    /// <summary>
    /// The unstaged review found nothing to check: the head offers to review the staged changes instead.
    /// </summary>
    public bool ShowsStagedInstead
    {
        get { return Kind == VerdictKind.NothingUnstaged; }
    }

    /// <summary>
    /// A finished review of the unstaged changes with files reviewed: its tile keeps the glyph of the unstaged changes and takes the
    /// verdict's colour.
    /// </summary>
    public bool IsUnstagedResult
    {
        get { return Kind == VerdictKind.UnstagedFindings || Kind == VerdictKind.UnstagedClean; }
    }

    public bool IsUnstagedFindings
    {
        get { return Kind == VerdictKind.UnstagedFindings; }
    }

    public bool IsUnstagedClean
    {
        get { return Kind == VerdictKind.UnstagedClean; }
    }

    public bool ShowsBlockUnstagedGlyph
    {
        get { return IsUnstagedFindings && HasBlocking; }
    }

    public bool ShowsWarnUnstagedGlyph
    {
        get { return IsUnstagedFindings && !HasBlocking; }
    }

    /// <summary>
    /// The warn tile of a staged review holds the glyph of the staged changes; the warn tile of the unstaged review holds its own.
    /// </summary>
    public bool ShowsWarnStagedGlyph
    {
        get { return IsStagedFindings && !HasBlocking; }
    }

    /// <summary>
    /// The index of the staged changes could not be read: the tile is the red one and carries the alert.
    /// </summary>
    public bool IsUnreadable
    {
        get { return Kind == VerdictKind.StagedUnreadable; }
    }

    /// <summary>
    /// The review of the staged or of the unstaged changes found something that would block.
    /// </summary>
    public bool HasBlocking { get; init; }

    /// <summary>
    /// A finished review of the staged changes: its tile keeps the glyph of the staged changes and takes the verdict's colour.
    /// </summary>
    public bool IsStagedResult
    {
        get { return Kind == VerdictKind.StagedFindings || Kind == VerdictKind.StagedClean; }
    }

    public bool ShowsBlockTile
    {
        get { return IsRefused || (IsStagedFindings && HasBlocking) || ShowsBlockUnstagedGlyph; }
    }

    public bool ShowsWarnTile
    {
        get { return ShowsWarnStagedGlyph || ShowsWarnUnstagedGlyph; }
    }

    public bool IsAllowedTile
    {
        get { return IsAllowed; }
    }

    public bool ShowsBlockStagedGlyph
    {
        get { return IsStagedFindings && HasBlocking; }
    }

    public bool IsStagedClean
    {
        get { return Kind == VerdictKind.StagedClean; }
    }

    public bool ShowsCheckTile
    {
        get { return IsAllowed && !IsStagedResult && !IsUnstagedResult; }
    }

    public bool HasStagedFiles
    {
        get { return StagedFiles.Count > 0; }
    }

    public bool HasMoreFiles
    {
        get { return MoreFiles.Length > 0; }
    }

    /// <summary>
    /// Whether the line that says what the review leaves out is a quiet fact (the staged changes) and not a strip.
    /// </summary>
    public bool LeavesOutQuiet { get; init; }

    public bool LeavesOutAsFact
    {
        get { return LeavesOutUncommitted && LeavesOutQuiet; }
    }

    /// <summary>
    /// The index of the staged changes could not be read: the block offers "Try again" in place of a review.
    /// </summary>
    public bool ShowsTryAgain { get; init; }

    public bool ShowsCheckAgain
    {
        get { return Kind == VerdictKind.NothingStaged; }
    }

    /// <summary>
    /// What git said when the index could not be read, as the first sentence of the body, which is the red one; empty otherwise.
    /// </summary>
    public string ProblemFirst { get; init; } = string.Empty;

    /// <summary>
    /// What to do about it, in the rest of the body.
    /// </summary>
    public string ProblemRest { get; init; } = string.Empty;

    public bool HasProblem
    {
        get { return ProblemFirst.Length > 0; }
    }

    public string ProblemSpoken
    {
        get { return $"{ProblemFirst} {ProblemRest}"; }
    }

    public bool HasContentLine
    {
        get { return ContentLine.Length > 0; }
    }

    public string LeadBefore
    {
        get
        {
            if(LeadCode.Length == 0)
                return Lead;

            var lead = Lead.AsSpan();
            var codeAt = lead.IndexOf(LeadCode, StringComparison.Ordinal);

            return lead.Slice(0, codeAt).ToString();
        }
    }

    public string LeadAfter
    {
        get
        {
            if(LeadCode.Length == 0)
                return string.Empty;

            var lead = Lead.AsSpan();
            var codeAt = lead.IndexOf(LeadCode, StringComparison.Ordinal);

            return lead.Slice(codeAt + LeadCode.Length).ToString();
        }
    }

    public bool HasTail
    {
        get
        {
            return HeadingTail.Length > 0;
        }
    }

    /// <summary>
    /// The block before a review: nothing reviewed yet, for a push or for a folder. It holds the logo and the run button.
    /// </summary>
    public bool HasEmblem
    {
        get
        {
            return Kind == VerdictKind.NoReview || Kind == VerdictKind.StagedReady || Kind == VerdictKind.NothingStaged;
        }
    }

    public bool HasButton
    {
        get
        {
            return Kind == VerdictKind.NoReview || Kind == VerdictKind.StagedReady || Kind == VerdictKind.UnstagedReady;
        }
    }

    public bool IsFolderFindings
    {
        get
        {
            return Kind == VerdictKind.FolderFindings;
        }
    }

    /// <summary>
    /// Findings that count but refuse nothing, in a folder, in the staged changes or in the unstaged changes: the solid badge.
    /// </summary>
    public bool IsCountedFindings
    {
        get
        {
            return Kind == VerdictKind.FolderFindings || Kind == VerdictKind.StagedFindings || Kind == VerdictKind.UnstagedFindings;
        }
    }

    public bool IsStagedFindings
    {
        get
        {
            return Kind == VerdictKind.StagedFindings;
        }
    }

    public IReadOnlyList<CountPieceViewModel> Counts { get; }

    public IReadOnlyList<FactViewModel> Facts { get; }

    public bool HasLead
    {
        get
        {
            return Lead.Length > 0;
        }
    }

    public bool HasCounts
    {
        get
        {
            return Counts.Count > 0;
        }
    }

    public bool HasFacts
    {
        get
        {
            return Facts.Count > 0;
        }
    }

    public bool HasBadge
    {
        get
        {
            var push = Kind == VerdictKind.Refused || Kind == VerdictKind.AllowedWithWarnings || Kind == VerdictKind.AllowedClean;
            var counted = Kind == VerdictKind.FolderFindings || Kind == VerdictKind.FolderClean || Kind == VerdictKind.StagedFindings || Kind == VerdictKind.StagedClean;

            return Kind == VerdictKind.Running || Kind == VerdictKind.Incomplete || push || counted || IsUnstagedResult;
        }
    }

    public bool IsRefused
    {
        get
        {
            return Kind == VerdictKind.Refused;
        }
    }

    public bool IsAllowed
    {
        get
        {
            var push = Kind == VerdictKind.AllowedWithWarnings || Kind == VerdictKind.AllowedClean;

            return push || Kind == VerdictKind.FolderClean || Kind == VerdictKind.StagedClean || Kind == VerdictKind.UnstagedClean;
        }
    }

    public bool IsIncomplete
    {
        get
        {
            return Kind == VerdictKind.Incomplete;
        }
    }

    public bool IsRunning
    {
        get
        {
            return Kind == VerdictKind.Running;
        }
    }

    /// <summary>
    /// The head of a result before a review shows the idle tile (the well with its ring); not when the index cannot be read, and not
    /// while the review started from that head runs, when the tile turns.
    /// </summary>
    public bool ShowsIdleTile
    {
        get
        {
            return !IsUnreadable && !IsRunning;
        }
    }

    public static VerdictViewModel Blank(VerdictKind kind, string heading, string lead)
    {
        return new VerdictViewModel(new VerdictParts
        {
            Kind = kind,
            Heading = heading,
            Lead = lead,
            Counts = _noCounts,
            Facts = _noFacts
        });
    }

    public static VerdictViewModel Running()
    {
        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.Running,
            Heading = "Reviewing",
            Lead = string.Empty,
            Counts = _noCounts,
            Facts = _noFacts
        });
    }
}