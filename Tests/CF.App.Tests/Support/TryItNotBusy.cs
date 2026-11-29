using CF.App.Rules.Page;

namespace CF.App.Tests.Support;

/// <summary>
/// The condition that Try it is not running a rule.
/// </summary>
internal sealed class TryItNotBusy
{
    private readonly TryItViewModel _tryIt;

    public TryItNotBusy(TryItViewModel tryIt)
    {
        _tryIt = tryIt;
    }

    /// <summary>
    /// Tells whether Try it is idle.
    /// </summary>
    /// <returns>True when Try it is not running a rule.</returns>
    public bool Holds()
    {
        return !_tryIt.IsBusy;
    }
}