using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Adapters.Git;

/// <summary>
/// Discovers the unstaged changes of a repository by running git: the unresolved conflicts first, then the tracked files
/// that differ from the active index, then the files git neither tracks nor ignores.
/// </summary>
/// <remarks>
/// <para>Git is asked through read-only commands only (<c>ls-files</c> and <c>diff-files</c>), with the file system monitor
/// off and the active index, an alternate one included, named on every command. Nothing writes the index, the refs or the
/// objects, and nothing is checked out or copied.</para>
/// <para>The identity of the index is taken before the conflict check, by the tracked reading, and after the last listing;
/// a discovery whose index changed anywhere in between fails, so the whole of it describes one index. The files of the
/// working folder are only observed: nothing makes the discovery an atomic snapshot of them, and a caller that reads them
/// compares this discovery with a later one.</para>
/// <para>Every file git neither tracks nor ignores is a whole addition, in a new folder and before the first commit too. A
/// nested repository, which git lists as its folder, is left out with a note. A link is never followed: an untracked link,
/// and a file git reached through a linked folder (as git for Windows does through a junction), are left out with a note.
/// The fingerprint of an untracked file is its size with a digest of its bytes when a language reads it, and its size with
/// its time of last writing otherwise.</para>
/// <para>A path the caller leaves out, tracked or not, is dropped by its name alone, before any of this: git is asked for no
/// patch of it, and a filter on it, a file that a generator removes after git listed it, a link or a nested repository there
/// neither fails the discovery nor gets a note. The conflict check and the identity of the index cover every path.</para>
/// </remarks>
public sealed class UnstagedGitChanges : IUnstagedChanges
{
    private static string IndexVariable { get; } = "GIT_INDEX_FILE";
    private static string LiteralPathsVariable { get; } = "GIT_LITERAL_PATHSPECS";
    private static string IndexChanged { get; } = "the index changed while the unstaged changes were read; review again";
    private static string WorkingFolderChanged { get; } = "the working folder changed while the unstaged changes were read; review again";
    private static string Unreadable { get; } = "unreadable";

    private readonly GitRunner _git;
    private readonly UnstagedGitDiff _tracked;

    /// <summary>
    /// Creates the adapter.
    /// </summary>
    /// <param name="processRunner">Runs the git command and gives back what it printed.</param>
    public UnstagedGitChanges(IProcessRunner processRunner)
    {
        ArgumentNullException.ThrowIfNull(processRunner);

        _git = new GitRunner(processRunner);
        _tracked = new UnstagedGitDiff(_git);
    }

    /// <inheritdoc />
    public UnstagedChangeList Read(RepositoryLocation repository, Func<string, string> languageOf, Func<string, bool> skipExcluded = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(languageOf);

        return Read(repository, UnstagedGitDiff.ActiveIndexOf(repository), languageOf, skipExcluded);
    }

    /// <summary>
    /// Discovers the unstaged changes against the index named.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="indexFile">The absolute path of the index to compare with.</param>
    /// <param name="languageOf">Gives the identifier of the language that owns a path, or nothing when no language does.</param>
    /// <param name="skipExcluded">Says whether the caller leaves a path out, or null when it leaves none out.</param>
    /// <returns>The changed files with their lines and the identity of the discovery, or a failed list that says why.</returns>
    /// <exception cref="GitException">Git could not run one of its commands, or ran out of time.</exception>
    internal UnstagedChangeList Read(RepositoryLocation repository, string indexFile, Func<string, string> languageOf, Func<string, bool> skipExcluded = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(indexFile);
        ArgumentNullException.ThrowIfNull(languageOf);

        var before = TryIdentityOfIndex(indexFile);

        if(before == null)
            return UnstagedChangeList.Failed($"the index {indexFile} cannot be read; check that it is readable and review again");

        var environment = EnvironmentFor(indexFile);
        var unmerged = ReadUnmergedPaths(repository, environment);

        if(unmerged == null)
            return UnstagedChangeList.Failed("git listed the unresolved conflicts in a form CommitFence does not read; review again");

        if(unmerged.Count > 0)
            return UnstagedChangeList.Unmerged(unmerged);

        var tracked = _tracked.Read(repository, indexFile, languageOf, skipExcluded);

        if(!tracked.Succeeded)
            return tracked;

        if(string.CompareOrdinal(before, tracked.IndexIdentity) != 0)
            return UnstagedChangeList.Failed(IndexChanged);

        var untracked = new UntrackedReading(repository.WorkFolder, languageOf);

        ReadUntracked(repository, environment, untracked, skipExcluded);

        if(untracked.Failure != null)
            return UnstagedChangeList.Failed(untracked.Failure);

        if(string.CompareOrdinal(before, TryIdentityOfIndex(indexFile)) != 0)
            return UnstagedChangeList.Failed(IndexChanged);

        return Combine(before, tracked, untracked);
    }

    private static string TryIdentityOfIndex(string indexFile)
    {
        try
        {
            return UnstagedGitDiff.IdentityOfIndex(indexFile);
        }
        catch(IOException)
        {
            return null;
        }
        catch(UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static Dictionary<string, string> EnvironmentFor(string indexFile)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal);

        // the same index for every command, as the tracked reading names it
        environment[IndexVariable] = indexFile;
        environment[LiteralPathsVariable] = "1";

        return environment;
    }

    private static List<string> CommonArguments()
    {
        return new List<string> { "-c", "core.quotepath=false", "-c", "core.fsmonitor=false" };
    }

    /// <summary>
    /// The paths the index holds unresolved conflicts for, each once; nothing when git's listing has a shape it should not
    /// have. Each record of <c>ls-files --unmerged -z</c> is <c>mode object stage</c>, a tab, and the path.
    /// </summary>
    private List<string> ReadUnmergedPaths(RepositoryLocation repository, Dictionary<string, string> environment)
    {
        var arguments = CommonArguments();

        arguments.AddRange(new string[] { "ls-files", "--unmerged", "-z" });

        var listing = _git.RunChecked(repository, arguments, environment, null);
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var remaining = listing.AsSpan();

        while(remaining.Length > 0)
        {
            var record = TextPieces.TakeNext(ref remaining, '\0');

            if(record.IsEmpty)
                continue;

            var tab = record.IndexOf('\t');

            if(tab < 0 || tab == record.Length - 1)
                return null;

            var path = record.Slice(tab + 1).ToString();

            if(seen.Add(path))
                paths.Add(path);
        }

        return paths;
    }

    private void ReadUntracked(RepositoryLocation repository, Dictionary<string, string> environment, UntrackedReading reading, Func<string, bool> skipExcluded)
    {
        var arguments = CommonArguments();

        arguments.AddRange(new string[] { "ls-files", "--others", "--exclude-standard", "-z" });

        var listing = _git.RunChecked(repository, arguments, environment, null);
        var remaining = listing.AsSpan();

        while(remaining.Length > 0 && reading.Failure == null)
        {
            var record = TextPieces.TakeNext(ref remaining, '\0');

            if(record.IsEmpty)
                continue;

            var path = record.ToString();

            // a path left out may be gone already, or lead anywhere: only its name is looked at
            if(skipExcluded != null && skipExcluded(path))
                continue;

            ReadUntrackedEntry(reading, path);
        }
    }

    private static void ReadUntrackedEntry(UntrackedReading reading, string path)
    {
        // git lists a nested repository as its folder, with a slash at the end, and nothing inside it
        if(path.EndsWith('/'))
        {
            reading.NestedRepositories.Add(path.TrimEnd('/'));
            return;
        }

        if(!IsInsideRepository(path))
        {
            reading.Failure = $"git listed {path}, which is not a path inside the repository; review again";
            return;
        }

        var linkedFolder = reading.LinkOnTheWayTo(path);

        if(linkedFolder == null)
        {
            reading.Failure = WorkingFolderChanged;
            return;
        }

        if(linkedFolder.Length > 0)
        {
            reading.AddLink(linkedFolder);
            return;
        }

        reading.ReadFile(path);
    }

    /// <summary>
    /// Whether a path git gave is relative to the top of the repository and stays inside it: no root, no empty, current or
    /// parent folder in it, and on Windows no drive or separator of its own (elsewhere both are ordinary letters of a name).
    /// </summary>
    private static bool IsInsideRepository(string path)
    {
        if(path.StartsWith('/'))
            return false;

        if(OperatingSystem.IsWindows() && (path.Contains('\\') || path.Contains(':')))
            return false;

        var remaining = path.AsSpan();

        while(remaining.Length > 0)
        {
            var segment = TextPieces.TakeNext(ref remaining, '/');

            if(segment.IsEmpty || segment.SequenceEqual(".") || segment.SequenceEqual(".."))
                return false;
        }

        return true;
    }

    private static UnstagedChangeList Combine(string identity, UnstagedChangeList tracked, UntrackedReading untracked)
    {
        var files = new List<ChangedFile>();
        var trackedPaths = new HashSet<string>(StringComparer.Ordinal);
        var fingerprints = new Dictionary<string, string>(StringComparer.Ordinal);
        var notes = new List<string>();

        foreach(var file in tracked.Files)
        {
            files.Add(file);
            trackedPaths.Add(file.Path);

            var fingerprint = tracked.FingerprintOf(file.Path);

            if(fingerprint.Length > 0)
                fingerprints[file.Path] = fingerprint;
        }

        foreach(var file in untracked.Files)
        {
            // an intent-to-add entry is tracked: its tracked entry is the one kept
            if(trackedPaths.Contains(file.Path))
                continue;

            files.Add(file);
            fingerprints[file.Path] = untracked.Fingerprints[file.Path];
        }

        notes.AddRange(tracked.Notes);
        notes.AddRange(untracked.Notes());

        return UnstagedChangeList.Found(identity, files, fingerprints, notes);
    }

    /// <summary>
    /// What the reading of the untracked files has found so far.
    /// </summary>
    private sealed class UntrackedReading
    {
        private readonly string _workFolder;
        private readonly Func<string, string> _languageOf;
        private readonly Dictionary<string, bool> _linkedFolders = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly List<string> _links = new List<string>();

        public UntrackedReading(string workFolder, Func<string, string> languageOf)
        {
            _workFolder = workFolder;
            _languageOf = languageOf;
        }

        public List<ChangedFile> Files { get; } = new List<ChangedFile>();

        public Dictionary<string, string> Fingerprints { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public List<string> NestedRepositories { get; } = new List<string>();

        /// <summary>
        /// Why the reading failed; nothing while it has not.
        /// </summary>
        public string Failure { get; set; }

        /// <summary>
        /// The first folder on the way from the top of the repository to the path, or the path itself, that is a link,
        /// relative to the top; empty when none is; nothing when the path is gone or cannot be looked at.
        /// </summary>
        public string LinkOnTheWayTo(string path)
        {
            for(var i = 0; i < path.Length; i++)
            {
                if(path[i] != '/')
                    continue;

                var folder = path.AsSpan(0, i).ToString();
                var isLink = IsLinkedFolder(folder);

                if(!isLink.HasValue)
                    return null;

                if(isLink.Value)
                    return folder;
            }

            var entryIsLink = IsLink(new FileInfo(FullPathOf(path)));

            if(!entryIsLink.HasValue)
                return null;

            return entryIsLink.Value ? path : string.Empty;
        }

        /// <summary>
        /// Counts a link once, however many files git listed through it.
        /// </summary>
        public void AddLink(string path)
        {
            if(!_links.Contains(path))
                _links.Add(path);
        }

        /// <summary>
        /// Adds a regular untracked file as a whole addition, with its fingerprint; a file that is gone, or is not a file,
        /// fails the reading, since the working folder changed after git listed it. A file that cannot be read is added.
        /// </summary>
        public void ReadFile(string path)
        {
            var file = new FileInfo(FullPathOf(path));

            if(!file.Exists)
            {
                Failure = WorkingFolderChanged;
                return;
            }

            var language = _languageOf(path);

            Files.Add(new ChangedFile
            {
                Path = path,
                Language = language,
                Status = ChangeStatus.Added,
                ChangedLines = new List<LineRange> { LineRange.ForWholeFile() }
            });

            // a file that cannot be read keeps its place: the capture that reads it reports it for that file alone
            Fingerprints[path] = FingerprintOf(file, language != null);
        }

        public List<string> Notes()
        {
            var notes = new List<string>();

            AddNote(notes, NestedRepositories, "The nested repository {0} was not reviewed; it is a repository of its own.", "The nested repositories {0} were not reviewed; each is a repository of its own.");
            AddNote(notes, _links, "The new link {0} was not followed.", "The new links {0} were not followed.");

            return notes;
        }

        private static void AddNote(List<string> notes, List<string> paths, string one, string many)
        {
            if(paths.Count == 0)
                return;

            paths.Sort(StringComparer.Ordinal);

            var format = paths.Count == 1 ? one : many;

            notes.Add(string.Format(CultureInfo.InvariantCulture, format, string.Join(", ", paths)));
        }

        private bool? IsLinkedFolder(string folder)
        {
            if(_linkedFolders.TryGetValue(folder, out var known))
                return known;

            var isLink = IsLink(new DirectoryInfo(FullPathOf(folder)));

            if(isLink.HasValue)
                _linkedFolders[folder] = isLink.Value;

            return isLink;
        }

        private string FullPathOf(string path)
        {
            return Path.Combine(_workFolder, path);
        }

        /// <summary>
        /// Whether the entry is a symbolic link or a junction, without following it; nothing when it cannot be looked at.
        /// </summary>
        private static bool? IsLink(FileSystemInfo entry)
        {
            try
            {
                return entry.LinkTarget != null;
            }
            catch(IOException)
            {
                return null;
            }
            catch(UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// The size of the file with a digest of its bytes when a language reads it, or with its time of last writing when
        /// none does; a fixed word when the file cannot be read.
        /// </summary>
        private static string FingerprintOf(FileInfo file, bool readsAsSource)
        {
            try
            {
                if(!readsAsSource)
                    return "size:" + file.Length.ToString(CultureInfo.InvariantCulture) + ";written:" + file.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);

                // shared for writing and deleting, so that an editor saving the file is never kept from doing so
                using(var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    return "size:" + stream.Length.ToString(CultureInfo.InvariantCulture) + ";sha256:" + Convert.ToHexStringLower(SHA256.HashData(stream));
                }
            }
            catch(IOException)
            {
                return Unreadable;
            }
            catch(UnauthorizedAccessException)
            {
                return Unreadable;
            }
        }
    }
}