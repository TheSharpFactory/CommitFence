namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review was asked so many times and its result is shown.
/// </summary>
internal sealed class ReviewRunsSettled
{
    private readonly ReviewHost _host;
    private readonly int _runs;

    public ReviewRunsSettled(ReviewHost host, int runs)
    {
        _host = host;
        _runs = runs;
    }

    public bool Holds()
    {
        return _host.Review.Scopes.Count == _runs && !_host.Model.IsBusy && _host.Model.HasResult;
    }
}