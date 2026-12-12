using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Core.Rules.Settings;
using CF.Integration.Tests;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// A rerun of the unstaged changes while their result is on the page: the result stays in view, the strip names the time it was
/// reviewed, and Copy all, each finding's copy button and each fix are paused, through their commands and when executed directly,
/// until the run ends. A first run and a run of another kind hold nothing, and moving the choice pauses only the held result.
/// </summary>
public sealed class UnstagedRerunCommandTests
{
    private static TimeSpan Wait { get; } = TimeSpan.FromSeconds(60);

    private static int FixableLine { get; } = 6;

    /// <summary>
    /// While the rerun is held, every action that hands the held result over or changes its files refuses, the strip reads the time
    /// of the held result and not the time the rerun started, and folding still works. When the run ends with a result, the new
    /// result's actions answer as usual and the strip is gone.
    /// </summary>
    [AvaloniaFact]
    public async Task ARerunPausesTheHeldResultUntilItEnds()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = Shell(scratch, fixture))
            {
                var review = shell.Model.Review;
                var clipboard = new FakeClipboard();

                review.Clipboard = clipboard;
                await FirstUnstagedRunAsync(shell);
                var held = review.FileGroups;
                var fixable = await PreparedFixableAsync(review);
                var reviewedAt = TimeOf(shell.Clock.Now);

                Assert.True(review.CopyAll.CopyCommand.CanExecute(null));
                Assert.True(fixable.ApplyFixCommand.CanExecute(null));
                Assert.False(review.ShowsPreviousUnstagedResult);

                using(var gate = new ManualResetEventSlim())
                {
                    shell.Clock.Now = shell.Clock.Now.AddMinutes(5);
                    var run = StartHeldRun(shell, gate);

                    Assert.True(review.ShowsPreviousUnstagedResult);
                    Assert.Equal($"Showing the review from {reviewedAt} until this one finishes. Copying and fixes are paused.", review.PreviousUnstagedResultText);
                    Assert.Equal($"Showing the review from {reviewedAt}", review.PreviousUnstagedResultCue);
                    Assert.DoesNotContain(TimeOf(shell.Clock.Now), review.PreviousUnstagedResultText, StringComparison.Ordinal);
                    Assert.Same(held, review.FileGroups);
                    Assert.True(review.CanCopyAll);
                    Assert.False(review.CopyAll.CopyCommand.CanExecute(null));
                    AssertFindingsPaused(review, true);

                    await review.CopyAll.CopyCommand.ExecuteAsync(null);
                    await fixable.Copy.CopyCommand.ExecuteAsync(null);
                    await fixable.ApplyFixCommand.ExecuteAsync(null);

                    Assert.Null(clipboard.Text);
                    Assert.False(fixable.IsFixed);
                    Assert.Equal(FixReviewFixture.Before, File.ReadAllBytes(fixture.PathToSource));

                    var openAll = review.OpenAllText;

                    review.ToggleAllCommand.Execute(null);
                    Assert.NotEqual(openAll, review.OpenAllText);

                    gate.Set();
                    await run;
                }

                Assert.False(review.ShowsPreviousUnstagedResult);
                Assert.Equal(string.Empty, review.PreviousUnstagedResultText);
                Assert.Equal(string.Empty, review.PreviousUnstagedResultCue);
                Assert.NotSame(held, review.FileGroups);
                Assert.True(review.CopyAll.CopyCommand.CanExecute(null));
                Assert.False(fixable.IsPausedForRerun);
                AssertFindingsPaused(review, false);

                var fresh = await PreparedFixableAsync(review);

                Assert.True(fresh.ApplyFixCommand.CanExecute(null));
            }
        }
    }

    /// <summary>
    /// A rerun that fails, for bad settings or for an error nobody expected, puts back the verdict before it, with its time fact, and
    /// the held result's actions answer as before the run.
    /// </summary>
    /// <param name="badSettings">Whether the run fails on the settings file rather than on an unexpected error.</param>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARerunThatFailsGivesTheHeldResultItsActionsBack(bool badSettings)
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = Shell(scratch, fixture))
            {
                var review = shell.Model.Review;

                await FirstUnstagedRunAsync(shell);
                var held = review.FileGroups;
                var verdict = review.Verdict;
                var fixable = await PreparedFixableAsync(review);

                using(var gate = new ManualResetEventSlim())
                {
                    shell.Review.Failure = badSettings ? new SettingsException("The value of severity must be block or warn.", 4, 17) : new InvalidOperationException("The disk went away.");
                    var run = StartHeldRun(shell, gate);

                    Assert.True(review.ShowsPreviousUnstagedResult);
                    AssertFindingsPaused(review, true);

                    gate.Set();
                    await run;
                }

                Assert.Same(verdict, review.Verdict);
                Assert.True(HasTimeFact(review.Verdict));
                Assert.True(review.HasBanner);
                Assert.Same(held, review.FileGroups);
                Assert.False(review.ShowsPreviousUnstagedResult);
                Assert.True(review.CanCopyAll);
                Assert.True(review.CopyAll.CopyCommand.CanExecute(null));
                Assert.True(fixable.ApplyFixCommand.CanExecute(null));
                AssertFindingsPaused(review, false);
            }
        }
    }

    /// <summary>
    /// A first run holds no result: no strip, and Copy all is not shown.
    /// </summary>
    [AvaloniaFact]
    public async Task AFirstRunHoldsNothing()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = Shell(scratch, fixture))
            {
                var review = shell.Model.Review;

                review.SelectedChoice = review.Choices[3];
                using(var gate = new ManualResetEventSlim())
                {
                    var run = StartHeldRun(shell, gate);

                    Assert.False(review.ShowsPreviousUnstagedResult);
                    Assert.Equal(string.Empty, review.PreviousUnstagedResultText);
                    Assert.False(review.CanCopyAll);

                    gate.Set();
                    await run;
                }

                Assert.False(review.ShowsPreviousUnstagedResult);
                Assert.True(review.CopyAll.CopyCommand.CanExecute(null));
            }
        }
    }

    /// <summary>
    /// A rerun of a folder keeps the behaviour it had: nothing is held or paused.
    /// </summary>
    [AvaloniaFact]
    public async Task ARerunOfAnotherKindHoldsNothing()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = Shell(scratch, fixture))
            {
                var review = shell.Model.Review;

                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);
                review.SelectedChoice = review.Choices[2];
                await review.RunCommand.ExecuteAsync(null);
                using(var gate = new ManualResetEventSlim())
                {
                    var run = StartHeldRun(shell, gate);

                    Assert.False(review.ShowsPreviousUnstagedResult);
                    Assert.True(review.CopyAll.CopyCommand.CanExecute(null));
                    AssertFindingsPaused(review, false);

                    gate.Set();
                    await run;
                }
            }
        }
    }

    /// <summary>
    /// Moving the choice during a held rerun leaves the other kind's page as usual, and coming back finds the held result still
    /// paused. When the run ends on another page, the unstaged page shows the new result with nothing paused.
    /// </summary>
    [AvaloniaFact]
    public async Task MovingTheChoicePausesOnlyTheHeldResult()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = Shell(scratch, fixture))
            {
                var review = shell.Model.Review;

                await FirstUnstagedRunAsync(shell);
                var held = review.FileGroups;

                using(var gate = new ManualResetEventSlim())
                {
                    var run = StartHeldRun(shell, gate);

                    review.SelectedChoice = review.Choices[2];
                    Assert.False(review.ShowsPreviousUnstagedResult);
                    Assert.True(review.CopyAll.CopyCommand.CanExecute(null));

                    review.SelectedChoice = review.Choices[3];
                    Assert.Same(held, review.FileGroups);
                    Assert.True(review.ShowsPreviousUnstagedResult);
                    Assert.False(review.CopyAll.CopyCommand.CanExecute(null));

                    review.SelectedChoice = review.Choices[2];
                    gate.Set();
                    await run;
                }

                Assert.False(review.ShowsPreviousUnstagedResult);
                review.SelectedChoice = review.Choices[3];
                Assert.NotSame(held, review.FileGroups);
                Assert.False(review.ShowsPreviousUnstagedResult);
                Assert.True(review.CopyAll.CopyCommand.CanExecute(null));
                AssertFindingsPaused(review, false);
            }
        }
    }

    private static ShellHost Shell(TestFolder scratch, FixReviewFixture fixture)
    {
        var shell = new ShellHost(new ShellHostParts
        {
            FileRules = FixReviewFixture.FileRules,
            Fixes = fixture,
            ParentFolder = scratch.Path
        });

        shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;

        return shell;
    }

    private static async Task FirstUnstagedRunAsync(ShellHost shell)
    {
        var review = shell.Model.Review;

        File.WriteAllBytes(Path.Combine(shell.RepositoryPath, FixReviewFixture.Source), FixReviewFixture.Before);
        review.SelectedChoice = review.Choices[3];
        await review.RunCommand.ExecuteAsync(null);

        Assert.True(review.HasResult);
        Assert.True(review.CanCopyAll);
    }

    /// <summary>
    /// Starts a run that waits at the gate, and returns once the review has begun.
    /// </summary>
    private static Task StartHeldRun(ShellHost shell, ManualResetEventSlim gate)
    {
        shell.Review.Entered.Reset();
        shell.Review.Gate = gate;
        var run = shell.Model.Review.RunCommand.ExecuteAsync(null);

        Assert.True(shell.Review.Entered.Wait(Wait));

        return run;
    }

    private static async Task<FindingViewModel> PreparedFixableAsync(ReviewViewModel review)
    {
        var fixable = FindingAtLine(review, FixableLine);

        if(!fixable.IsOpen)
            fixable.IsOpen = true;

        await fixable.Preparation;
        Assert.True(fixable.OffersFix);

        return fixable;
    }

    private static FindingViewModel FindingAtLine(ReviewViewModel review, int line)
    {
        foreach(var group in review.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                if(finding.Line.HasValue && finding.Line.Value == line)
                    return finding;
            }
        }

        throw new InvalidOperationException($"No finding at line {line}.");
    }

    private static void AssertFindingsPaused(ReviewViewModel review, bool paused)
    {
        Assert.NotEmpty(review.FileGroups);
        foreach(var group in review.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                Assert.Equal(paused, finding.IsPausedForRerun);
                Assert.Equal(!paused, finding.Copy.CopyCommand.CanExecute(null));
                if(paused)
                    Assert.False(finding.ApplyFixCommand.CanExecute(null));
            }
        }
    }

    private static bool HasTimeFact(VerdictViewModel verdict)
    {
        foreach(var fact in verdict.Facts)
        {
            if(fact.IsTime)
                return true;
        }

        return false;
    }

    private static string TimeOf(DateTimeOffset time)
    {
        return time.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}