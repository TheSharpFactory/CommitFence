namespace CF.Tests.Review.Support;

/// <summary>
/// Updates HEAD on a fake git repository when invoked as a callback.
/// </summary>
internal sealed class MoveHeadToCommit
{
    private readonly FakeGit _git;
    private readonly string _commitName;

    public MoveHeadToCommit(FakeGit git, string commitName)
    {
        _git = git;
        _commitName = commitName;
    }

    public void Run()
    {
        _git.Name("HEAD", _commitName);
    }
}