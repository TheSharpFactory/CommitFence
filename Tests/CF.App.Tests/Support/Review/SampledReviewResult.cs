using CF.Core.Changes;
using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review the Review screen is given to run: it makes a new result of the sample for every scope it is asked about, so that two
/// reviews never share one result.
/// </summary>
internal sealed class SampledReviewResult
{
    private readonly ResultSample _sample;

    public SampledReviewResult(ResultSample sample)
    {
        _sample = sample;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        return Samples.Result(_sample);
    }
}