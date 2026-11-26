using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Tells what the index holds now, so that the app can say how many files a review of the staged changes would look at, and
/// whether there is anything to review.
/// </summary>
public sealed class StagedScopeFinder
{
    private const int _shortCommit = 7;

    private readonly IGit _git;
    private readonly IWorkingStatus _status;

    /// <summary>
    /// Creates the finder.
    /// </summary>
    public StagedScopeFinder(IGit git, IWorkingStatus status)
    {
        _git = git;
        _status = status;
    }

    /// <summary>
    /// Answers for the repository that holds the folder.
    /// </summary>
    public StagedAnswer Find(string folder)
    {
        try
        {
            var repository = _git.FindRepository(folder);
            if(repository == null)
                return StagedAnswer.Unknown("The folder is not inside a git repository.");

            var status = _status.Read(repository);
            var head = _git.ResolveCommit(repository, "HEAD");
            var indexTree = _git.WriteStagedTree(repository);
            var baseTree = _git.ResolveTree(repository, "HEAD") ?? _git.EmptyTree(repository);
            return StagedAnswer.Of(status.Staged, status.Unstaged.Count, status.StagedFileHasUnstagedChanges, head == null ? string.Empty : head[.._shortCommit], indexTree, baseTree);
        }
        catch(GitException exception)
        {
            return StagedAnswer.Unknown("git could not be asked: " + exception.Message);
        }
    }
}
