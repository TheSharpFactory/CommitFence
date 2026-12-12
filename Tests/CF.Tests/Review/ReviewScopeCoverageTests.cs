using System;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The failure of a review's scope is marked when it is made, and keeps the name, the status and the kind reports have always
/// given it. A file that happens to carry the same name is a different entry, and a run keeps both.
/// </summary>
public sealed class ReviewScopeCoverageTests
{
    private static string Reason { get; } = "the index changed while the review read the changed files; review again";

    /// <summary>
    /// The scope's failure is "review scope", failed and of the file kind, as before, and only the factory marks it.
    /// </summary>
    [Fact]
    public void TheScopeFailureKeepsItsReportedNameAndIsMarked()
    {
        var scope = Coverage.ForReviewScope(Reason);
        var file = new Coverage("review scope", CoverageStatus.Failed, Reason);

        Assert.Equal("review scope", Coverage.ReviewScope);
        Assert.Equal(Coverage.ReviewScope, scope.What);
        Assert.Equal(CoverageStatus.Failed, scope.Status);
        Assert.Equal(CoverageKind.File, scope.Kind);
        Assert.Equal(Reason, scope.Reason);
        Assert.True(scope.IsReviewScope);

        Assert.False(file.IsReviewScope);
        Assert.False(new Coverage("src/Ledger.cs", CoverageStatus.Failed, Reason, CoverageKind.File).IsReviewScope);
    }

    /// <summary>
    /// A run drops a repeated entry, but the scope's failure and a file named like it, with the same words, are two entries.
    /// </summary>
    [Fact]
    public void ARunKeepsTheScopeFailureAndAFileOfTheSameNameApart()
    {
        var run = new ReviewRun();

        run.AddCoverage(Coverage.ForReviewScope(Reason));
        run.AddCoverage(new Coverage(Coverage.ReviewScope, CoverageStatus.Failed, Reason));
        run.AddCoverage(Coverage.ForReviewScope(Reason));
        run.AddCoverage(new Coverage(Coverage.ReviewScope, CoverageStatus.Failed, Reason));

        var result = run.ToResult(TimeSpan.Zero);
        var marked = 0;

        foreach(var entry in result.Coverage)
        {
            if(entry.IsReviewScope)
                marked++;
        }

        Assert.Equal(2, result.Coverage.Count);
        Assert.Equal(1, marked);
    }
}