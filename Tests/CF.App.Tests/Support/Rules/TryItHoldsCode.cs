using CF.App.Rules.Page;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The condition a test waits for after it puts code in the box of Try it: the box holds exactly that code.
/// </summary>
internal sealed class TryItHoldsCode
{
    private readonly TryItViewModel _tryIt;
    private readonly string _code;

    public TryItHoldsCode(TryItViewModel tryIt, string code)
    {
        _tryIt = tryIt;
        _code = code;
    }

    public bool IsMet()
    {
        return string.CompareOrdinal(_tryIt.Code, _code) == 0;
    }
}