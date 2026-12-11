namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review was asked so many times and is no longer running, whatever it answered.
/// </summary>
internal sealed class ReviewRunsEnded
{
    private readonly ReviewHost _host;
    private readonly int _runs;

    public ReviewRunsEnded(ReviewHost host, int runs)
    {
        _host = host;
        _runs = runs;
    }

    public bool Holds()
    {
        return _host.Review.Scopes.Count == _runs && !_host.Model.IsBusy;
    }
}