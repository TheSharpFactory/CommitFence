namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One answer for the first build and another for the retry that lets rules through.
/// </summary>
internal sealed class RetryBuildAnswer
{
    private readonly BuildAnswer _first;
    private readonly BuildAnswer _retry;

    public RetryBuildAnswer(BuildAnswer first, BuildAnswer retry)
    {
        _first = first;
        _retry = retry;
    }

    public BuildAnswer Answer(BuildCall call)
    {
        return call.LetThrough.Count == 0 ? _first : _retry;
    }
}