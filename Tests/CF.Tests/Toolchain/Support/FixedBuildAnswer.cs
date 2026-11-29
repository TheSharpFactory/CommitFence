namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A build that answers every call the same way.
/// </summary>
internal sealed class FixedBuildAnswer
{
    private readonly BuildAnswer _answer;

    public FixedBuildAnswer(BuildAnswer answer)
    {
        _answer = answer;
    }

    public BuildAnswer Answer(BuildCall call)
    {
        return _answer;
    }
}