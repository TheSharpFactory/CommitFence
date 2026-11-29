using CF.Core.Changes;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The push the tests of the staged changes review: the main branch to origin, as a new commit on a remote that has nothing yet.
/// </summary>
internal static class MainBranchPush
{
    public static PushScopeAnswer Of(string commit)
    {
        var pushed = new PushedRef("refs/heads/main", commit + new string('0', 33), "refs/heads/main", new string('0', 40));
        var refs = PushedRefs.FromRefs(new PushedRef[] { pushed });

        return PushScopeAnswer.Found(ReviewScope.ForPush("origin", "https://example.com/r.git", refs), "main", "origin");
    }
}