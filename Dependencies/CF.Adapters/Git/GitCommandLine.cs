using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Adapters.Git;

/// <summary>
/// Answers the product's questions about a repository by running the git command, on git's own objects and refs.
/// </summary>
public sealed class GitCommandLine : IGit, IDoctorGit, IWorkingStatus
{
    private static string EndOfOptions { get; } = "--end-of-options";
    private static int FilesPerTextReading { get; } = 50;

    private static readonly FrozenDictionary<string, string> _literalPaths = CreateLiteralPaths();

    private readonly GitRunner _git;

    /// <summary>
    /// Creates the adapter.
    /// </summary>
    /// <param name="processRunner">Runs the git command and gives back what it printed.</param>
    public GitCommandLine(IProcessRunner processRunner)
    {
        _git = new GitRunner(processRunner);
    }

    /// <inheritdoc />
    public RepositoryLocation FindRepository(string folder)
    {
        var result = _git.RunOutsideRepository(folder, new List<string> { "rev-parse", "--show-toplevel", "--absolute-git-dir" });

        if(result.ExitCode == -1)
            throw new GitException(string.IsNullOrWhiteSpace(result.Error) ? GitRunner.Describe(new List<string> { "rev-parse" }, result) : result.Error);

        var lines = SplitLines(result.Output);

        if(result.ExitCode != 0 || lines.Count != 2)
            return null;

        return new RepositoryLocation(lines[0], lines[1]);
    }

    /// <inheritdoc />
    public bool IsShallow(RepositoryLocation repository)
    {
        var output = _git.RunChecked(repository, new List<string> { "rev-parse", "--is-shallow-repository" });

        return output.Trim() == "true";
    }

    /// <inheritdoc />
    public string ResolveCommit(RepositoryLocation repository, string revision)
    {
        return Resolve(repository, revision + "^{commit}");
    }

    /// <inheritdoc />
    public string ResolveTree(RepositoryLocation repository, string revision)
    {
        return Resolve(repository, revision + "^{tree}");
    }

    /// <inheritdoc />
    public string EmptyTree(RepositoryLocation repository)
    {
        var output = _git.RunChecked(repository, new List<string> { "hash-object", "-t", "tree", "--stdin" }, new Dictionary<string, string>(StringComparer.Ordinal), string.Empty);

        return output.Trim();
    }

    /// <inheritdoc />
    public IReadOnlyList<string> RemoteTrackingTips(RepositoryLocation repository, string remoteName)
    {
        var output = _git.RunChecked(repository, new List<string> { "for-each-ref", "--format=%(objectname)", $"refs/remotes/{remoteName}/" });

        return SplitLines(output);
    }

    /// <inheritdoc />
    public string CommonAncestor(RepositoryLocation repository, IReadOnlyList<string> commits)
    {
        if(commits.Count == 1)
            return commits[0];

        var arguments = new List<string> { "merge-base", "--octopus" };

        arguments.AddRange(commits);
        var result = _git.Run(repository, arguments);

        if(result.ExitCode == 1)
            return null;

        if(result.ExitCode != 0)
            throw new GitException(GitRunner.Describe(arguments, result));

        return result.Output.Trim();
    }

    /// <inheritdoc />
    public bool HasCommitsOutside(RepositoryLocation repository, string tip, IReadOnlyList<string> excluded)
    {
        var arguments = new List<string> { "rev-list", "--max-count=1", tip };

        if(excluded.Count > 0)
        {
            arguments.Add("--not");
            arguments.AddRange(excluded);
        }

        return _git.RunChecked(repository, arguments).Trim().Length > 0;
    }

    /// <inheritdoc />
    public bool HasUnpublishedLocalCommits(RepositoryLocation repository, string remoteName)
    {
        var arguments = new List<string> { "rev-list", "--max-count=1", "--branches", "--tags", "--not", $"--remotes={remoteName}" };

        return _git.RunChecked(repository, arguments).Trim().Length > 0;
    }

    /// <inheritdoc />
    public string WriteStagedTree(RepositoryLocation repository)
    {
        try
        {
            // the index names what is staged, so its copy lives in a folder of its own that only this user can open
            var copyFolder = Directory.CreateTempSubdirectory("commitfence-").FullName;

            try
            {
                return WriteTreeOfCopy(repository, Path.Combine(copyFolder, "index"));
            }
            finally
            {
                // git keeps its own lock beside the index it rewrites, and a git that was stopped at its time limit
                // leaves that lock behind: the whole folder goes
                DeleteIfPossible(copyFolder);
            }
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new GitException("what is staged cannot be read: " + exception.Message);
        }
    }

    private string WriteTreeOfCopy(RepositoryLocation repository, string copyPath)
    {
        CopyIndex(repository, copyPath);
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = copyPath };
        var result = _git.Run(repository, new List<string> { "write-tree" }, environment, null);

        if(result.ExitCode != 0)
            throw new GitException("what is staged cannot be read: " + result.Error.Trim());

        return result.Output.Trim();
    }

    private static void DeleteIfPossible(string folder)
    {
        try
        {
            Directory.Delete(folder, true);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // a failure while cleaning up must never replace the error that is already on its way; a scratch folder
            // left in the system's temporary folder harms nothing, and the next review uses a new one
        }
    }

    private static void CopyIndex(RepositoryLocation repository, string copyPath)
    {
        // git's write-tree also rewrites the index it reads (its cache of trees), so it is given a copy: the
        // developer's index stays byte for byte as it was
        var named = Environment.GetEnvironmentVariable("GIT_INDEX_FILE");
        var source = string.IsNullOrEmpty(named) ? Path.Combine(repository.GitDirectory, "index") : Path.GetFullPath(named, repository.WorkFolder);

        if(File.Exists(source))
            File.Copy(source, copyPath);
    }

    /// <inheritdoc />
    public string ReadFile(RepositoryLocation repository, string tree, string path)
    {
        if(!TreeHoldsFile(repository, tree, path))
            return null;

        return _git.RunChecked(repository, new List<string> { "cat-file", "blob", tree + ":" + path });
    }

    private bool TreeHoldsFile(RepositoryLocation repository, string tree, string path)
    {
        // git itself says whether the path is in the tree (a listing that is empty when it is not); a git that fails
        // here throws, so a failure is never read as "no such file"
        var listing = _git.RunChecked(repository, new List<string> { "ls-tree", "--full-tree", "-z", tree, "--", path }, _literalPaths, null);

        var remaining = listing.AsSpan();

        while(remaining.Length > 0)
        {
            var entry = TextPieces.TakeNext(ref remaining, '\0');

            if(IsBlobEntry(entry) && PathOfEntry(entry).SequenceEqual(path))
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> PathsDifferingInWorkFolder(RepositoryLocation repository, string tree, IReadOnlyList<string> paths, TreeOrigin origin)
    {
        if(paths.Count == 0)
            return new List<string>();

        try
        {
            // git's diff refreshes the index it reads (the stamps of the files it found equal), so it is given a copy in a
            // folder of its own: the developer's index stays byte for byte as it was, and nothing stays behind
            var copyFolder = Directory.CreateTempSubdirectory("commitfence-").FullName;

            try
            {
                var copyPath = Path.Combine(copyFolder, "index");

                // a commit's tree is compared with the repository's own index, never with the one the caller names (a hook's):
                // that one holds the files of a commit being made, not the files of the commit
                if(origin == TreeOrigin.StagedIndex)
                {
                    CopyIndex(repository, copyPath);
                }
                else
                {
                    CopyRepositoryIndex(repository, copyPath);
                }

                return ReadPathsDifferingFromCopy(repository, tree, paths, copyPath);
            }
            finally
            {
                DeleteIfPossible(copyFolder);
            }
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new GitException("the working folder cannot be compared with the tree: " + exception.Message);
        }
    }

    private List<string> ReadPathsDifferingFromCopy(RepositoryLocation repository, string tree, IReadOnlyList<string> paths, string copyPath)
    {
        var environment = new Dictionary<string, string>(_literalPaths, StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = copyPath };
        var differing = new List<string>();

        foreach(var batch in paths.Chunk(FilesPerTextReading))
        {
            var arguments = new List<string> { "--work-tree=" + repository.WorkFolder, "-c", "core.quotepath=false", "diff", "--name-only", "-z", "--no-ext-diff", "--no-textconv", "--no-renames", "--ignore-submodules=all", tree, "--" };

            arguments.AddRange(batch);
            differing.AddRange(TextPieces.NonEmptyPiecesOf(_git.RunChecked(repository, arguments, environment, null), '\0'));
        }

        return differing;
    }

    private static void CopyRepositoryIndex(RepositoryLocation repository, string copyPath)
    {
        var source = Path.Combine(repository.GitDirectory, "index");

        if(File.Exists(source))
            File.Copy(source, copyPath);
    }

    /// <inheritdoc />
    public string ReadDiff(RepositoryLocation repository, string before, string after)
    {
        return _git.RunChecked(repository, DiffArguments(before, after, false));
    }

    /// <inheritdoc />
    public string ReadDiffAsText(RepositoryLocation repository, string before, string after, IReadOnlyList<IReadOnlyList<string>> namesOfEachFile)
    {
        // the command line of the system has a limit on its length: the files are read in batches, and the two names of
        // a renamed file stay in the one batch so that git still sees the rename
        var diff = new StringBuilder();

        foreach(var batch in namesOfEachFile.Chunk(FilesPerTextReading))
        {
            var arguments = DiffArguments(before, after, true);

            AddNamesOfEachFile(arguments, batch);
            diff.Append(_git.RunChecked(repository, arguments, _literalPaths, null));
        }

        return diff.ToString();
    }

    private static void AddNamesOfEachFile(List<string> arguments, IReadOnlyList<IReadOnlyList<string>> namesOfEachFile)
    {
        foreach(var names in namesOfEachFile)
        {
            arguments.AddRange(names);
        }
    }

    private static List<string> DiffArguments(string before, string after, bool asText)
    {
        var arguments = new List<string> { "-c", "core.quotepath=false", "diff", "--no-ext-diff", "--no-textconv", "--no-color", "--find-renames", "--unified=0" };

        if(asText)
            arguments.Add("--text");

        arguments.AddRange(new string[] { "--src-prefix=a/", "--dst-prefix=b/", before, after, "--" });

        return arguments;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ListFiles(RepositoryLocation repository, string tree, string folder)
    {
        var arguments = new List<string> { "ls-tree", "-r", "-z", "--full-tree", tree };

        if(folder.Length > 0)
        {
            arguments.Add("--");
            arguments.Add(folder);
        }

        var listing = _git.RunChecked(repository, arguments, _literalPaths, null);

        var files = new List<string>();
        var remaining = listing.AsSpan();

        while(remaining.Length > 0)
        {
            var entry = TextPieces.TakeNext(ref remaining, '\0');

            if(IsBlobEntry(entry))
                files.Add(PathOfEntry(entry).ToString());
        }

        return files;
    }

    private static bool IsBlobEntry(ReadOnlySpan<char> entry)
    {
        var tab = entry.IndexOf('\t');

        return tab > 0 && entry.Slice(0, tab).Contains(" blob ", StringComparison.Ordinal);
    }

    private static ReadOnlySpan<char> PathOfEntry(ReadOnlySpan<char> entry)
    {
        return entry.Slice(entry.IndexOf('\t') + 1);
    }

    /// <inheritdoc />
    public string CurrentBranch(RepositoryLocation repository)
    {
        var branch = _git.Run(repository, new List<string> { "symbolic-ref", "--short", "--quiet", "HEAD" });

        if(branch.ExitCode == 0 && branch.Output.Trim().Length > 0)
            return branch.Output.Trim();

        var commit = _git.Run(repository, new List<string> { "rev-parse", "--short", "--verify", "--quiet", "HEAD" });

        if(commit.ExitCode == 0 && commit.Output.Trim().Length > 0)
            return commit.Output.Trim();

        return null;
    }

    /// <inheritdoc />
    public string CheckedOutBranch(RepositoryLocation repository)
    {
        var result = _git.Run(repository, new List<string> { "symbolic-ref", "--short", "--quiet", "HEAD" });

        return result.ExitCode == 0 && result.Output.Trim().Length > 0 ? result.Output.Trim() : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> RemoteNames(RepositoryLocation repository)
    {
        return SplitLines(_git.RunChecked(repository, new List<string> { "remote" }));
    }

    /// <inheritdoc />
    public string RemoteUrl(RepositoryLocation repository, string remoteName)
    {
        var result = _git.Run(repository, new List<string> { "remote", "get-url", "--push", EndOfOptions, remoteName });

        return result.ExitCode == 0 && result.Output.Trim().Length > 0 ? result.Output.Trim() : null;
    }

    /// <inheritdoc />
    public BranchUpstream Upstream(RepositoryLocation repository, string branch)
    {
        var remote = ReadConfig(repository, $"branch.{branch}.remote");
        var merge = ReadConfig(repository, $"branch.{branch}.merge");

        if(remote == null || merge == null)
            return null;

        return new BranchUpstream(remote, merge);
    }

    /// <inheritdoc />
    public string ConfiguredPushRemote(RepositoryLocation repository, string branch)
    {
        var pushRemote = ReadConfig(repository, $"branch.{branch}.pushRemote");

        if(pushRemote != null)
            return pushRemote;

        var pushDefault = ReadConfig(repository, "remote.pushDefault");

        if(pushDefault != null)
            return pushDefault;

        return ReadConfig(repository, $"branch.{branch}.remote");
    }

    /// <inheritdoc />
    public string PushDefault(RepositoryLocation repository)
    {
        return ReadConfig(repository, "push.default");
    }

    private string ReadConfig(RepositoryLocation repository, string key)
    {
        var result = _git.Run(repository, new List<string> { "config", "--get", key });

        return result.ExitCode == 0 && result.Output.Trim().Length > 0 ? result.Output.Trim() : null;
    }

    /// <inheritdoc />
    public bool HasUncommittedWork(RepositoryLocation repository, string folder)
    {
        // no lock and no refresh of the index, and no file system monitor started by the status
        var arguments = new List<string> { "--no-optional-locks", "-c", "core.fsmonitor=false", "status", "--porcelain=v1", "-z", "--untracked-files=normal", "--" };

        if(folder.Length > 0)
            arguments.Add(Pathspec(folder));

        return _git.RunChecked(repository, arguments).Length > 0;
    }

    /// <inheritdoc />
    public WorkingStatus Read(RepositoryLocation repository)
    {
        // every untracked file on its own line: a new folder is not one file
        var arguments = new List<string> { "--no-optional-locks", "-c", "core.fsmonitor=false", "status", "--porcelain=v1", "-z", "--untracked-files=all" };
        var output = _git.RunChecked(repository, arguments);
        var staged = new List<string>();
        var unstaged = new List<string>();
        var remaining = output.AsSpan();
        var followsRename = false;

        while(remaining.Length > 0)
        {
            var entry = TextPieces.TakeNext(ref remaining, '\0');

            if(entry.Length == 0)
                continue;

            // a rename or a copy is followed by the name it came from
            if(followsRename)
            {
                followsRename = false;
                continue;
            }

            followsRename = AddEntry(entry, staged, unstaged);
        }

        return new WorkingStatus(staged, unstaged);
    }

    /// <summary>
    /// Sorts one entry of the status into the staged and the unstaged paths. Says whether the entry is a rename or a
    /// copy, which the status follows with the name the file came from.
    /// </summary>
    private static bool AddEntry(ReadOnlySpan<char> entry, List<string> staged, List<string> unstaged)
    {
        if(entry.Length < 4)
            return false;

        var path = entry.Slice(3).ToString();

        if(entry[0] != ' ' && entry[0] != '?')
            staged.Add(path);

        if(entry[1] != ' ')
            unstaged.Add(path);

        return IsRenameOrCopy(entry[0]) || IsRenameOrCopy(entry[1]);
    }

    private static bool IsRenameOrCopy(char status)
    {
        return status == 'R' || status == 'C';
    }

    /// <summary>
    /// A folder as a pathspec: from the top of the repository, taken literally.
    /// </summary>
    private static string Pathspec(string folder)
    {
        return ":(top,literal)" + folder;
    }

    private string Resolve(RepositoryLocation repository, string expression)
    {
        var result = _git.Run(repository, new List<string> { "rev-parse", "--verify", "--quiet", EndOfOptions, expression });

        if(result.ExitCode == 0)
            return result.Output.Trim();

        if(result.ExitCode == 1)
            return null;

        throw new GitException(GitRunner.Describe(new List<string> { "rev-parse" }, result));
    }

    /// <inheritdoc />
    public string ReadVersion()
    {
        return _git.ReadVersion();
    }

    /// <inheritdoc />
    public string FindHook(RepositoryLocation repository, string hook)
    {
        var path = _git.RunChecked(repository, new List<string> { "rev-parse", "--path-format=absolute", "--git-path", "hooks/" + hook });

        return Path.GetFullPath(path.TrimEnd('\r', '\n'), repository.WorkFolder);
    }

    /// <inheritdoc />
    public string ReadHookSetting(RepositoryLocation repository, string key)
    {
        var arguments = new List<string> { "config", "--get", key };
        var result = _git.Run(repository, arguments);

        if(result.ExitCode == 0)
            return result.Output.TrimEnd('\r', '\n');

        if(result.ExitCode == 1)
            return null;

        throw new GitException(GitRunner.Describe(arguments, result));
    }

    private static FrozenDictionary<string, string> CreateLiteralPaths()
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);

        paths["GIT_LITERAL_PATHSPECS"] = "1";

        return paths.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static List<string> SplitLines(string output)
    {
        var lines = new List<string>();
        var remaining = output.AsSpan();

        while(remaining.Length > 0)
        {
            var line = TextPieces.TakeNext(ref remaining, '\n').Trim();

            if(line.Length > 0)
                lines.Add(line.ToString());
        }

        return lines;
    }
}