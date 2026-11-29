using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Tells what the index holds now, so that the app can say how many files a review of the staged changes would look at, and
/// whether there is anything to review.
/// </summary>
public sealed class StagedScopeFinder
{
    private static int ShortCommit { get; } = 7;
    private static int MostFilesRead { get; } = 60;
    private static int MostUnstagedListed { get; } = 8;

    private readonly IGit _git;
    private readonly IWorkingStatus _status;

    /// <summary>
    /// Creates the finder.
    /// </summary>
    /// <param name="git">Answers the questions about the repository.</param>
    /// <param name="status">Tells which files are staged and which have changes that are not staged.</param>
    public StagedScopeFinder(IGit git, IWorkingStatus status)
    {
        _git = git;
        _status = status;
    }

    /// <summary>
    /// Answers for the repository that holds the folder.
    /// </summary>
    /// <param name="folder">A folder inside the repository.</param>
    /// <returns>The staged files, or why they could not be found.</returns>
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
            var baseTree = _git.ResolveTree(repository, "HEAD");

            if(baseTree == null)
                baseTree = _git.EmptyTree(repository);

            var sizes = SizesOf(repository, indexTree, status.Staged);
            var unstaged = UnstagedOf(repository, baseTree, status);

            return new StagedAnswer
            {
                Staged = status.Staged,
                UnstagedCount = status.Unstaged.Count,
                StagedFileHasUnstagedChanges = status.StagedFileHasUnstagedChanges,
                HeadCommit = head == null ? string.Empty : head.AsSpan(0, ShortCommit).ToString(),
                IndexTree = indexTree,
                BaseTree = baseTree,
                Sizes = sizes,
                UnstagedFiles = unstaged
            };
        }
        catch(GitException exception)
        {
            return StagedAnswer.Unknown("git could not be asked: " + exception.Message);
        }
    }

    /// <summary>
    /// How many lines each staged file has, read from the tree of the index. A large number of files is not read: the lines then are
    /// not told, and the files still are.
    /// </summary>
    private List<StagedFileSize> SizesOf(RepositoryLocation repository, string indexTree, IReadOnlyList<string> staged)
    {
        if(staged.Count == 0 || staged.Count > MostFilesRead)
            return new List<StagedFileSize>();

        var sizes = new List<StagedFileSize>();

        foreach(var path in staged)
        {
            var text = _git.ReadFile(repository, indexTree, path);

            sizes.Add(new StagedFileSize(path, text == null ? 0 : CountLines(text)));
        }

        return sizes;
    }

    /// <summary>
    /// The first files with changes that are not staged, each said to be new when the last commit does not have it.
    /// </summary>
    private List<UnstagedFile> UnstagedOf(RepositoryLocation repository, string baseTree, WorkingStatus status)
    {
        var unstaged = new List<UnstagedFile>();

        foreach(var path in status.Unstaged.Take(MostUnstagedListed))
        {
            unstaged.Add(new UnstagedFile(path, _git.ReadFile(repository, baseTree, path) == null));
        }

        return unstaged;
    }

    private static int CountLines(string text)
    {
        var lines = 0;

        foreach(var character in text)
        {
            if(character == '\n')
                lines++;
        }

        return text.Length > 0 && !text.EndsWith('\n') ? lines + 1 : lines;
    }
}