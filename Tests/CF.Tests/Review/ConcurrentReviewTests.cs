using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CF.Adapters.Storage;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Two reviews of one repository at the same time share one private copy; the lock keeps the second out until the first
/// has read the last file of its tree.
/// </summary>
public sealed class ConcurrentReviewTests
{
    private static readonly string[] _expectedEvents = new string[] { "move:A", "asked:B", "read:// tree A", "move:B", "read:// tree B" };

    /// <summary>
    /// Concurrent reviews serialize on the repository lock so the second review does not overwrite the private copy mid-read.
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
            ((FakeSnapshots)harness.Snapshots).Moved = probe.OnTreeMoved;
            harness.ReviewLock = new ProbedReviewLock(new FileReviewLock(new FolderOfTest(Path.Combine(harness.Scratch, "locks"))), probe.OnLockAsked);

            var firstWork = new RangeReviewWork(harness, "base", "headA");
            var first = Task.Run(firstWork.Run);

            await probe.FirstIsReading;
            var secondWork = new RangeReviewWork(harness, "base", "headB");
            var second = Task.Run(secondWork.Run);

            await probe.SecondIsWaiting;

            // The second review has asked for the lock. It is held back when its thread sleeps in the lock's wait; a lock
            // that lets it through lets it run to its end. Either way the first review is released only after that, so a
            // lock that does not exclude cannot pass by being slow.
            while(!second.IsCompleted && !probe.SecondThread.ThreadState.HasFlag(ThreadState.WaitSleepJoin))
                Thread.Yield();

            probe.ReleaseFirst();
            var firstResult = await first;
            var secondResult = await second;

            Assert.Equal(_expectedEvents, probe.Events);
            Assert.Equal(ReviewOutcome.Blocked, firstResult.Outcome);
            Assert.Equal("src/Core.cs", Assert.Single(firstResult.Findings).File);
            Assert.Equal(ReviewOutcome.Clean, secondResult.Outcome);
        }
    }
}