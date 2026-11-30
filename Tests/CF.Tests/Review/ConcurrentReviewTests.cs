using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Two range reviews of one repository at the same time: a review that makes no build takes no review lock and moves no
/// private copy, so neither waits for the other and each reports its own tree.
/// </summary>
public sealed class ConcurrentReviewTests
{
    private static readonly string[] _expectedEvents = new string[] { "read:// tree A" };

    /// <summary>
    /// Two range reviews run at once each report the content of their own tree: the first is held while it reads its file
    /// in the working folder, and the second, whose tree is not on the disk and so is read from git, runs to its end.
    /// </summary>
    [Fact(Timeout = 120000)]
    public async Task ConcurrentReviewsKeepTheirOwnTrees()
    {
        var probe = new ConcurrentReviewProbe();

        using(var harness = new ReviewHarness())
        {
            var settings = ReviewSources.Settings(ReviewSources.Team010);

            harness.Fake.AddCommit("base", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Core.cs"] = "// tree base\n" });
            harness.Fake.AddCommit("headA", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Core.cs"] = "// tree A\n" + ReviewSources.Class("Core", ReviewSources.SignBad) }, "base");
            harness.Fake.AddCommit("headB", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Core.cs"] = "// tree B\n" + ReviewSources.Class("Core", ReviewSources.SignOk) }, "base");
            harness.FileSystem = new ObservedFileSystem(probe.BeforeRead, probe.AfterRead);

            // tree A is on the disk and is read from it; tree B is kept off the disk, so it is read from git
            harness.WriteCommitToWorkFolder("headA");

            var firstWork = new RangeReviewWork(harness, "base", "headA");
            var first = Task.Run(firstWork.Run);

            await probe.FirstIsReading;

            var secondWork = new RangeReviewWork(harness, "base", "headB");
            var secondResult = await Task.Run(secondWork.Run);

            // the second review ended while the first one was still held: nothing makes the one wait for the other
            Assert.False(first.IsCompleted);

            probe.ReleaseFirst();
            var firstResult = await first;

            Assert.Equal(_expectedEvents, probe.Events);
            Assert.Equal(ReviewOutcome.Blocked, firstResult.Outcome);
            Assert.Equal("src/Core.cs", Assert.Single(firstResult.Findings).File);
            Assert.Equal(ReviewOutcome.Clean, secondResult.Outcome);
            Assert.Empty(harness.FakeSnapshotStore.Moves);
        }
    }
}