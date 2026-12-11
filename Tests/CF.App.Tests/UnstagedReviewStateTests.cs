using System;
using System.Collections.Generic;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The unstaged review's own place among the kinds of review: a fourth kept state beside the push, the staged changes and the
/// folder, its state before a first run, and the words that name it. Nothing here runs a review.
/// </summary>
public sealed class UnstagedReviewStateTests
{
    /// <summary>
    /// The unstaged review comes after the three kinds that were there, so the choices at 0, 1 and 2 keep their places.
    /// </summary>
    [Fact]
    public void UnstagedComesAfterTheThreeKindsThatWereThere()
    {
        Assert.Equal(0, (int)ReviewKind.Push);
        Assert.Equal(1, (int)ReviewKind.Staged);
        Assert.Equal(2, (int)ReviewKind.Folder);
        Assert.Equal(3, (int)ReviewKind.Unstaged);
    }

    /// <summary>
    /// Before a first run the unstaged review says it was not reviewed yet and what it looks at, with git add in the code face,
    /// and borrows nothing from the push or the staged review.
    /// </summary>
    [Fact]
    public void BeforeAFirstRunTheUnstagedReviewHasItsOwnBlankState()
    {
        var unstaged = ReviewStates.Blank(ReviewKind.Unstaged);
        var staged = ReviewStates.Blank(ReviewKind.Staged);
        var push = ReviewStates.Blank(ReviewKind.Push);

        Assert.False(unstaged.HasResult);
        Assert.Null(unstaged.Result);
        Assert.Empty(unstaged.FileGroups);
        Assert.Equal(VerdictKind.NoReview, unstaged.Verdict.Kind);
        Assert.Equal("Unstaged changes", unstaged.Verdict.Heading);
        Assert.Equal("Not reviewed yet. CommitFence checks unstaged edits and reviews new files in full before you git add.", unstaged.Verdict.Lead);
        Assert.Equal("git add", unstaged.Verdict.LeadCode);
        Assert.Equal("Not reviewed yet. CommitFence checks unstaged edits and reviews new files in full before you ", unstaged.Verdict.LeadBefore);
        Assert.Equal(".", unstaged.Verdict.LeadAfter);
        Assert.Empty(unstaged.Verdict.Counts);
        Assert.Empty(unstaged.Verdict.Facts);
        Assert.NotEqual(staged.Verdict.Heading, unstaged.Verdict.Heading);
        Assert.NotEqual(push.Verdict.Lead, unstaged.Verdict.Lead);
        Assert.NotEqual(staged.Verdict.Lead, unstaged.Verdict.Lead);
    }

    /// <summary>
    /// The legacy kinds keep the blank states they had.
    /// </summary>
    [Fact]
    public void TheOtherKindsKeepTheirBlankStates()
    {
        Assert.Equal(ReviewVerdicts.Starting().Lead, ReviewStates.Blank(ReviewKind.Push).Verdict.Lead);
        Assert.Equal("Review the staged changes to see what the next commit would meet.", ReviewStates.Blank(ReviewKind.Staged).Verdict.Lead);
        Assert.Equal(ReviewVerdicts.NoFolderYet().Heading, ReviewStates.Blank(ReviewKind.Folder).Verdict.Heading);
    }

    /// <summary>
    /// Each kind keeps its own state: nothing is kept for the unstaged review until it is saved, saving it changes no other kind,
    /// and saving another kind leaves it alone, whichever way the choice moves.
    /// </summary>
    [Fact]
    public void EachKindKeepsItsOwnStateWhenTheChoiceMoves()
    {
        var states = new ReviewStates();
        var push = State("push");
        var staged = State("staged");
        var folder = State("folder");

        states.Save(ReviewKind.Push, push);
        states.Save(ReviewKind.Staged, staged);
        states.Save(ReviewKind.Folder, folder);

        Assert.Null(states.Of(ReviewKind.Unstaged));

        var unstaged = State("unstaged");

        states.Save(ReviewKind.Unstaged, unstaged);

        Assert.Same(push, states.Of(ReviewKind.Push));
        Assert.Same(staged, states.Of(ReviewKind.Staged));
        Assert.Same(folder, states.Of(ReviewKind.Folder));
        Assert.Same(unstaged, states.Of(ReviewKind.Unstaged));

        var laterStaged = State("staged again");
        var laterPush = State("push again");

        states.Save(ReviewKind.Staged, laterStaged);
        states.Save(ReviewKind.Push, laterPush);

        Assert.Same(unstaged, states.Of(ReviewKind.Unstaged));
        Assert.Same(folder, states.Of(ReviewKind.Folder));

        var laterUnstaged = State("unstaged again");

        states.Save(ReviewKind.Unstaged, laterUnstaged);

        Assert.Same(laterPush, states.Of(ReviewKind.Push));
        Assert.Same(laterStaged, states.Of(ReviewKind.Staged));
        Assert.Same(folder, states.Of(ReviewKind.Folder));
        Assert.Same(laterUnstaged, states.Of(ReviewKind.Unstaged));
    }

    /// <summary>
    /// A kind that is not one of the four is refused, not taken for the push.
    /// </summary>
    [Fact]
    public void AnUnknownKindIsRefusedRatherThanTakenForThePush()
    {
        var unknown = (ReviewKind)4;

        Assert.True(SaveRefuses(unknown));
        Assert.True(OfRefuses(unknown));
        Assert.True(BlankRefuses(unknown));
        Assert.True(ScopeNameRefuses(unknown));
    }

    /// <summary>
    /// A judgment kept only in the unstaged result is found there and named as the unstaged review's, not the folder's.
    /// </summary>
    [Fact]
    public void AJudgmentKeptInTheUnstagedResultIsNamedAsTheUnstagedReviews()
    {
        var states = new ReviewStates();
        var judgment = StructureSamples.Broken();
        var other = new StructureJudgment(Samples.Now.AddMinutes(1), null, Array.Empty<StructureBreach>());

        Assert.False(states.Holds(judgment));

        states.Save(ReviewKind.Push, State("push", ResultWith(other, ScopeKind.Push)));
        states.Save(ReviewKind.Unstaged, State("unstaged", ResultWith(judgment, ScopeKind.Unstaged)));

        Assert.True(states.Holds(judgment));
        Assert.Equal(ReviewKind.Unstaged, states.KindHolding(judgment));
        Assert.Equal(ReviewKind.Push, states.KindHolding(other));
    }

    /// <summary>
    /// The words that name the unstaged review in sentences and in its first fact are its own, never the push's or the staged
    /// changes'.
    /// </summary>
    [Fact]
    public void TheUnstagedReviewIsNamedInItsOwnWords()
    {
        Assert.Equal("the unstaged changes", CleanFilesViewModel.ScopeName(ReviewKind.Unstaged));
        Assert.Equal("the unstaged changes", CleanFilesViewModel.ScopeName(ReviewKind.Unstaged, "this push"));
        Assert.Equal("the staged changes", CleanFilesViewModel.ScopeName(ReviewKind.Staged));
        Assert.Equal("the folder", CleanFilesViewModel.ScopeName(ReviewKind.Folder));
        Assert.Equal("this push", CleanFilesViewModel.ScopeName(ReviewKind.Push, "this push"));
        Assert.Equal("On disk, against the staged copy", ReviewFactsRequest.WorkingCopyFact);

        var request = new ReviewFactsRequest { Kind = ReviewKind.Unstaged };

        Assert.Equal(ReviewKind.Unstaged, request.Kind);
        Assert.Equal(ReviewKind.Push, new ReviewFactsRequest().Kind);
    }

    private static bool SaveRefuses(ReviewKind kind)
    {
        try
        {
            new ReviewStates().Save(kind, State("other"));
        }
        catch(ArgumentOutOfRangeException)
        {
            return true;
        }

        return false;
    }

    private static bool OfRefuses(ReviewKind kind)
    {
        try
        {
            new ReviewStates().Of(kind);
        }
        catch(ArgumentOutOfRangeException)
        {
            return true;
        }

        return false;
    }

    private static bool BlankRefuses(ReviewKind kind)
    {
        try
        {
            ReviewStates.Blank(kind);
        }
        catch(ArgumentOutOfRangeException)
        {
            return true;
        }

        return false;
    }

    private static bool ScopeNameRefuses(ReviewKind kind)
    {
        try
        {
            CleanFilesViewModel.ScopeName(kind);
        }
        catch(ArgumentOutOfRangeException)
        {
            return true;
        }

        return false;
    }

    private static ReviewResult ResultWith(StructureJudgment judgment, ScopeKind scope)
    {
        return new ReviewResult
        {
            Outcome = ReviewOutcome.Clean,
            Findings = Array.Empty<Finding>(),
            Coverage = Array.Empty<Coverage>(),
            Scope = scope,
            StructureJudgment = judgment
        };
    }

    private static ReviewState State(string label, ReviewResult result = null)
    {
        var blank = ReviewStates.Blank(ReviewKind.Push);

        return new ReviewState
        {
            Verdict = VerdictViewModel.Blank(VerdictKind.NoReview, label, label),
            HasResult = result != null,
            FileGroups = new List<FileGroupViewModel>(),
            Panel = blank.Panel,
            FilesLine = label,
            OpenAllText = blank.OpenAllText,
            RuleRows = new List<RuleRowViewModel>(),
            RulesHead = string.Empty,
            ChosenRule = null,
            ShowAllText = string.Empty,
            Result = result,
            RuleInfos = new Dictionary<Finding, RuleInfo>(),
            ResultTarget = string.Empty,
            ResultLabel = label,
            Reasons = blank.Reasons,
            CleanPushLine = string.Empty
        };
    }
}