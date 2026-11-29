using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// A review with no finding of the files the test holds: it reads the files on every call, so a test can change them between two runs.
/// </summary>
internal sealed class CleanReviewOfFiles
{
    private readonly IReadOnlyList<Coverage> _coverage;

    public CleanReviewOfFiles(IReadOnlyList<Coverage> coverage)
    {
        _coverage = coverage;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        return Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Clean,
            Coverage = _coverage
        });
    }
}