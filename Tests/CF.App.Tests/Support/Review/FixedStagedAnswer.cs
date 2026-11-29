using CF.Core.Changes;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The staged changes the Review screen finds: every folder it asks about gets the one answer this holds.
/// </summary>
internal sealed class FixedStagedAnswer
{
    private readonly StagedAnswer _answer;

    public FixedStagedAnswer(StagedAnswer answer)
    {
        _answer = answer;
    }

    public StagedAnswer Answer(string folder)
    {
        return _answer;
    }
}