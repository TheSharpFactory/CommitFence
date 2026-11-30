using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// What a review does when git cannot answer: it says which git operation failed and the review is incomplete, never a
/// pass.
/// </summary>
public sealed class GitFailureTests
{
    private static readonly string[] _prePushHookCommand = new string[] { "review", "--hook", "pre-push", "origin", "local" };

    /// <summary>
    /// A git diff failure marks a range review incomplete and names the failing command, whether the diff of the range or
    /// the comparison of the working folder with the tree (there is no checkout) fails or times out.
    /// </summary>
    /// <param name="scenario">The git failure scenario under test.</param>
    [Theory]
    [InlineData("MissingObjectInTheDiff")]
    [InlineData("ComparisonThatTimesOut")]
    public void GitReadFailureLeavesReviewIncomplete(string scenario)
    {
        using(var harness = new ReviewHarness())
        {
            var runner = CreateGitScript(harness, scenario);

            // a review that makes no build reads the settings file in the working folder
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));
            harness.Git = new GitCommandLine(runner);

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("base", "head"), null);

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);

            var failed = ReviewResults.SingleFailedCoverage(result.Coverage);

            if(string.CompareOrdinal(scenario, "MissingObjectInTheDiff") == 0)
            {
                Assert.Contains("git diff failed", failed.Reason, StringComparison.Ordinal);

                var request = SingleRequestWithArgument(runner.Requests, "diff");

                Assert.Equal("1", request.Environment["GIT_NO_LAZY_FETCH"]);
                return;
            }

            Assert.Contains("git diff failed: git did not finish within 120 seconds", failed.Reason, StringComparison.Ordinal);
            Assert.Contains("base..head", failed.What, StringComparison.Ordinal);
            Assert.Single(runner.Requests, new RequestWithArgument("--name-only").Matches);
            Assert.DoesNotContain(runner.Requests, new RequestWithArgument("read-tree").Matches);
        }
    }

    /// <summary>
    /// A checkout timeout on an earlier pushed ref leaves the lock clean so later refs still review.
    /// </summary>
    [Fact]
    public void ACheckoutTimeoutDoesNotPreventReviewingTheNextPushedRef()
    {
        using(var harness = new ReviewHarness())
        {
            var slow = harness.Fake.AddCommit("slow", new Dictionary<string, string>(StringComparer.Ordinal) { ["about.txt"] = "first ref\n" });
            var breaking = harness.Fake.AddCommit("breaking", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010),
                ["Core.cs"] = ReviewSources.Class("Core", ReviewSources.SignBad)
            });
            var checkout = new SlowRefCheckoutScript(harness.Fake);
            var runner = new ScriptedProcessRunner()
                .Route(new RequestWithArgument("read-tree").Matches, checkout.Run)
                .Route(new RequestWithArgument("diff-files").Matches, AnswerEmptyOutput);

            harness.Snapshots = new GitSnapshotStore(runner, new FolderOfTest(Path.Combine(harness.Scratch, "data")));
            var zero = new string('0', 40);
            var input = $"refs/heads/slow {slow} refs/heads/slow {zero}\nrefs/heads/main {breaking} refs/heads/main {zero}\n";

            var review = harness.RunWithInput(_prePushHookCommand, input);

            Assert.Contains("refs/heads/slow: incomplete: git read-tree failed: checkout timed out", review.Text, StringComparison.Ordinal);
            Assert.Contains("error TEAM010", review.Text, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Blocked, review.ExitCode);
        }
    }

    private static ProcessRequest SingleRequestWithArgument(IReadOnlyList<ProcessRequest> requests, string argument)
    {
        var matcher = new RequestWithArgument(argument);
        var matches = new List<ProcessRequest>();

        foreach(var candidate in requests)
        {
            if(matcher.Matches(candidate))
                matches.Add(candidate);
        }

        return Assert.Single(matches);
    }

    private static ProcessResult AnswerEmptyOutput(ProcessRequest request)
    {
        return ScriptedProcessRunner.Output(string.Empty);
    }

    private static ProcessResult AnswerVerify(ProcessRequest request)
    {
        return ScriptedProcessRunner.Output(ResolveRevision(request.Arguments[request.Arguments.Count - 1]) + "\n");
    }

    private static ProcessResult AnswerComparisonTimeout(ProcessRequest request)
    {
        return new ProcessResult(-2, string.Empty, "git did not finish within 120 seconds and was stopped", true);
    }

    private static ScriptedProcessRunner CreateGitScript(ReviewHarness harness, string scenario)
    {
        var diff = string.CompareOrdinal(scenario, "MissingObjectInTheDiff") == 0
            ? ScriptedProcessRunner.Failure(128, "fatal: unable to read the object of this commit")
            : ScriptedProcessRunner.Output("diff --git a/src/Core.cs b/src/Core.cs\n--- a/src/Core.cs\n+++ b/src/Core.cs\n@@ -1 +1 @@\n-before\n+after\n");
        var topLevel = new RepositoryTopLevelAnswer(harness.RepositoryFolder);
        var diffAnswer = new FixedProcessAnswer(diff);

        return new ScriptedProcessRunner()
            .Route(new RequestWithArgument("--show-toplevel").Matches, topLevel.Answer)
            .Route(new RequestWithArgument("--verify").Matches, AnswerVerify)
            .Route(new RequestWithArgument("--name-only").Matches, AnswerComparisonTimeout)
            .Route(new RequestWithArgument("diff").Matches, diffAnswer.Answer);
    }

    /// <summary>
    /// The object a name stands for: the commit of a revision, or, written with ^{tree}, its tree.
    /// </summary>
    private static string ResolveRevision(string expression)
    {
        var span = expression.AsSpan();
        var cut = span.IndexOf('^');
        var name = span.Slice(0, cut).ToString();
        var suffix = span.Slice(cut);

        return FakeGit.IdOf(suffix.Equals("^{tree}", StringComparison.Ordinal) ? "tree of " + name : name);
    }
}