using CF.Core.Changes;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The push the Review screen finds: every folder it asks about gets the one answer this holds.
/// </summary>
internal sealed class FixedPushScope
{
    private readonly PushScopeAnswer _answer;

    public FixedPushScope(PushScopeAnswer answer)
    {
        _answer = answer;
    }

    public PushScopeAnswer Answer(string folder)
    {
        return _answer;
    }
}