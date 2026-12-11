using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Adapters.Git;

/// <summary>
/// Reads the tracked files of the working folder that differ from the active index, with the lines git's patch changed in
/// each: the tracked half of a discovery of unstaged changes. Untracked files and the conflict check before it belong to
/// the caller.
/// </summary>
/// <remarks>
/// <para>Git is asked through its plumbing only (<c>diff-files</c>), with the file system monitor off and the index named
/// explicitly, so the developer's index, an alternate one included, is never refreshed or rewritten. A file whose stamps
/// changed and whose bytes did not has no patch and is left out.</para>
/// <para>A file a language reads that git's attributes mark binary is asked for once more as text, so that it gets its real
/// hunks; a binary file no language reads is never read as text and is only counted in a note. A change of mode alone, a
/// submodule and a changed link are left out. A typechange from a link to a file is an addition; from a file to a link, a
/// deletion.</para>
/// <para>Each file of the list carries a fingerprint: a digest of git's patch for it, the full blob names included, so that
/// a later reading that saw another change gives another fingerprint.</para>
/// </remarks>
internal sealed class UnstagedGitDiff
{
    private static string FileHeaderPrefix { get; } = "diff --git ";
    private static string SourcePrefix { get; } = "a/";
    private static string WorkingPrefix { get; } = "b/";
    private static string LinkMode { get; } = "120000";
    private static string SubmoduleMode { get; } = "160000";
    private static string IndexVariable { get; } = "GIT_INDEX_FILE";
    private static string LiteralPathsVariable { get; } = "GIT_LITERAL_PATHSPECS";
    private static string NoIndexIdentity { get; } = "no-index";
    private static string EscapeLetters { get; } = "abtnvfr";
    private static int FilesPerTextReading { get; } = 50;
    private static string PatchDisagrees { get; } = "git's patch of the working folder names a file its listing did not; review again";

    private readonly GitRunner _git;

    public UnstagedGitDiff(GitRunner git)
    {
        _git = git;
    }

    /// <summary>
    /// The index git compares the working folder with: the file git's environment names (resolved from the top of the
    /// working folder, where git runs), otherwise the repository's own index.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <returns>The absolute path of the active index; the file may not exist yet in a repository nothing was added to.</returns>
    public static string ActiveIndexOf(RepositoryLocation repository)
    {
        var named = Environment.GetEnvironmentVariable(IndexVariable);

        if(string.IsNullOrEmpty(named))
            return Path.Combine(repository.GitDirectory, "index");

        return Path.GetFullPath(named, repository.WorkFolder);
    }

    /// <summary>
    /// What identifies the index file as it is now: a digest of its bytes, or a fixed word when there is no file.
    /// </summary>
    /// <param name="indexFile">The absolute path of the index.</param>
    /// <returns>The identity; two readings with the same identity read the same index.</returns>
    /// <exception cref="IOException">The file exists and cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file exists and may not be read.</exception>
    public static string IdentityOfIndex(string indexFile)
    {
        if(!File.Exists(indexFile))
            return NoIndexIdentity;

        // shared for writing and deleting, so that git, which replaces the index by renaming a new file over it, is never
        // kept from doing so while the digest is taken
        using(var stream = new FileStream(indexFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            return "sha256:" + Convert.ToHexStringLower(SHA256.HashData(stream));
        }
    }

    /// <summary>
    /// Reads the tracked changes of the working folder against the index.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="indexFile">The absolute path of the index to compare with, such as <see cref="ActiveIndexOf" /> gives.</param>
    /// <param name="languageOf">Gives the identifier of the language that owns a path, or nothing when no language does.</param>
    /// <returns>
    /// The tracked files that changed, with their lines and fingerprints, and the identity of the index; or a list that
    /// failed for unmerged paths, for an index that changed during the reading, or for a source git gave no lines for.
    /// </returns>
    /// <exception cref="GitException">Git could not run one of its commands, or ran out of time.</exception>
    public UnstagedChangeList Read(RepositoryLocation repository, string indexFile, Func<string, string> languageOf)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(indexFile);
        ArgumentNullException.ThrowIfNull(languageOf);

        var identity = TryIdentityOfIndex(indexFile);

        if(identity == null)
            return UnstagedChangeList.Failed($"the index {indexFile} cannot be read; check that it is readable and review again");

        var environment = EnvironmentFor(indexFile);
        var entries = ReadEntries(repository, environment);

        if(entries == null)
            return UnstagedChangeList.Failed("git listed the changed files in a form CommitFence does not read; review again");

        var unmerged = UnmergedPathsOf(entries);

        if(unmerged.Count > 0)
            return UnstagedChangeList.Unmerged(unmerged);

        var reading = ReadPatches(repository, environment, entries, languageOf);

        if(reading.Failure != null)
            return UnstagedChangeList.Failed(reading.Failure);

        if(string.CompareOrdinal(identity, TryIdentityOfIndex(indexFile)) != 0)
            return UnstagedChangeList.Failed("the index changed while its changes were read; review again");

        return UnstagedChangeList.Found(identity, reading.Files, reading.Fingerprints, reading.Notes());
    }

    private static string TryIdentityOfIndex(string indexFile)
    {
        try
        {
            return IdentityOfIndex(indexFile);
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

        // the index is named on every command, so that all of them, and the identity, read the same file
        environment[IndexVariable] = indexFile;
        environment[LiteralPathsVariable] = "1";

        return environment;
    }

    private static List<string> CommonArguments()
    {
        return new List<string> { "-c", "core.quotepath=false", "-c", "core.fsmonitor=false" };
    }

    /// <summary>
    /// The tracked entries git sees as different from the index, in git's order; nothing when the listing has a shape it
    /// should not have. An entry whose stamps alone changed is among them: only its patch tells it apart.
    /// </summary>
    private List<RawEntry> ReadEntries(RepositoryLocation repository, Dictionary<string, string> environment)
    {
        var arguments = CommonArguments();

        arguments.AddRange(new string[] { "diff-files", "--raw", "-z", "--no-renames", "--ignore-submodules=dirty" });

        var listing = _git.RunChecked(repository, arguments, environment, null);
        var entries = new List<RawEntry>();
        var remaining = listing.AsSpan();

        while(remaining.Length > 0)
        {
            var meta = TextPieces.TakeNext(ref remaining, '\0');

            if(meta.Length == 0)
                continue;

            if(remaining.Length == 0 || !meta.StartsWith(':'))
                return null;

            var path = TextPieces.TakeNext(ref remaining, '\0');
            var entry = RawEntry.Read(meta, path.ToString());

            if(entry == null)
                return null;

            entries.Add(entry);
        }

        return entries;
    }

    private static List<string> UnmergedPathsOf(List<RawEntry> entries)
    {
        var paths = new List<string>();

        foreach(var entry in entries)
        {
            if(entry.Status == EntryStatus.Unmerged)
                paths.Add(entry.Path);
        }

        return paths;
    }

    private TrackedReading ReadPatches(RepositoryLocation repository, Dictionary<string, string> environment, List<RawEntry> entries, Func<string, string> languageOf)
    {
        var reading = new TrackedReading(languageOf);

        if(entries.Count == 0)
            return reading;

        var patch = _git.RunChecked(repository, PatchArguments(false), environment, null);
        var sections = SectionsOf(patch, entries);

        if(sections == null)
        {
            reading.Failure = PatchDisagrees;
            return reading;
        }

        foreach(var entry in entries)
        {
            ReadEntry(reading, entry, sections);
        }

        if(reading.Failure == null && reading.NeedText.Count > 0)
            ReadAsText(repository, environment, reading);

        return reading;
    }

    private static List<string> PatchArguments(bool asText)
    {
        var arguments = CommonArguments();

        arguments.AddRange(new string[] { "diff-files", "-p", "-U0", "--inter-hunk-context=0", "--no-renames", "--no-ext-diff", "--no-textconv", "--ignore-submodules=dirty", "--no-color", "--no-relative", "--full-index", "--src-prefix=" + SourcePrefix, "--dst-prefix=" + WorkingPrefix });

        if(asText)
            arguments.Add("--text");

        return arguments;
    }

    private static void ReadEntry(TrackedReading reading, RawEntry entry, Dictionary<string, string> sections)
    {
        if(entry.Touches(SubmoduleMode) && !(entry.Status == EntryStatus.TypeChanged && entry.WorkingMode.StartsWith("100", StringComparison.Ordinal)))
            return;

        sections.TryGetValue(HeaderOf(entry.Path), out var section);

        if(entry.Status == EntryStatus.Deleted)
        {
            reading.Add(entry.Path, ChangeStatus.Deleted, new List<LineRange>(), section);
            return;
        }

        if(entry.Status == EntryStatus.Added)
        {
            reading.AddWholeAddition(entry.Path, section);
            return;
        }

        if(entry.Status == EntryStatus.TypeChanged)
        {
            ReadTypeChange(reading, entry, section);
            return;
        }

        if(entry.Status == EntryStatus.Modified)
        {
            ReadModification(reading, entry, section);
            return;
        }

        reading.Failure = $"git listed {entry.Path} with a kind of change CommitFence does not read; review again";
    }

    /// <summary>
    /// A file that became a link is gone as a file; a link that became a file is all new. A link is never followed.
    /// </summary>
    private static void ReadTypeChange(TrackedReading reading, RawEntry entry, string section)
    {
        if(string.CompareOrdinal(entry.WorkingMode, LinkMode) == 0)
        {
            reading.LinksNotFollowed++;
            reading.Add(entry.Path, ChangeStatus.Deleted, new List<LineRange>(), section);
            return;
        }

        reading.AddWholeAddition(entry.Path, section);
    }

    private static void ReadModification(TrackedReading reading, RawEntry entry, string section)
    {
        if(string.CompareOrdinal(entry.WorkingMode, LinkMode) == 0)
        {
            reading.LinksNotFollowed++;
            return;
        }

        // git lists a file whose stamps changed, and its patch is empty when the bytes did not
        if(section == null)
            return;

        var lines = HunksOf(section, reading.LanguageOf);

        if(lines == null)
        {
            if(reading.LanguageOf(entry.Path) == null)
            {
                reading.BinaryNotRead++;
            }
            else
            {
                reading.NeedText.Add(entry);
            }

            return;
        }

        // a change of mode alone has no hunk
        if(lines.Count == 0)
            return;

        reading.Add(entry.Path, ChangeStatus.Modified, lines, section);
    }

    /// <summary>
    /// The sources git wrote without lines because their attributes mark them binary, asked for once more as text: each must
    /// now have hunks, or the reading failed, since a source whose changed lines are unknown cannot be judged by them.
    /// </summary>
    private void ReadAsText(RepositoryLocation repository, Dictionary<string, string> environment, TrackedReading reading)
    {
        var patch = new StringBuilder();

        foreach(var batch in reading.NeedText.Chunk(FilesPerTextReading))
        {
            var arguments = PatchArguments(true);

            arguments.Add("--");

            foreach(var entry in batch)
            {
                arguments.Add(entry.Path);
            }

            patch.Append(_git.RunChecked(repository, arguments, environment, null));
        }

        var sections = SectionsOf(patch.ToString(), reading.NeedText);

        if(sections == null)
        {
            reading.Failure = PatchDisagrees;
            return;
        }

        foreach(var entry in reading.NeedText)
        {
            var lines = sections.TryGetValue(HeaderOf(entry.Path), out var section) ? HunksOf(section, reading.LanguageOf) : null;

            if(lines == null || lines.Count == 0)
            {
                reading.Failure = $"git gave no changed lines for {entry.Path}, which is read as source; review again, or check its attributes";
                return;
            }

            reading.Add(entry.Path, ChangeStatus.Modified, lines, section);
        }
    }

    /// <summary>
    /// The lines git's patch of one file changed: its hunks and removal points, in order. Nothing when git wrote the file
    /// as binary; an empty list when it wrote no hunk, such as for a change of mode alone.
    /// </summary>
    private static List<LineRange> HunksOf(string section, Func<string, string> languageOf)
    {
        var lines = new List<LineRange>();

        foreach(var file in UnifiedDiffParser.Parse(section, languageOf))
        {
            foreach(var range in file.ChangedLines)
            {
                // the parser stands in the whole file for a file git wrote without lines
                if(range.IsWholeFile)
                    return null;

                lines.Add(range);
            }
        }

        return lines;
    }

    /// <summary>
    /// The patch cut at each file's header, by that header. Git names each file by the path its listing gave, quoted as it
    /// quotes names, so a section whose header is not one of the listed paths means the two readings disagree: nothing is
    /// returned then, and nothing of the patch is trusted.
    /// </summary>
    private static Dictionary<string, string> SectionsOf(string patch, List<RawEntry> entries)
    {
        var expected = new HashSet<string>(StringComparer.Ordinal);

        foreach(var entry in entries)
        {
            expected.Add(HeaderOf(entry.Path));
        }

        var sections = new Dictionary<string, StringBuilder>(StringComparer.Ordinal);
        var current = (StringBuilder)null;
        var remaining = patch.AsSpan();

        while(remaining.Length > 0)
        {
            var line = TextPieces.TakeNext(ref remaining, '\n');

            if(line.StartsWith(FileHeaderPrefix, StringComparison.Ordinal))
            {
                current = StartSection(sections, expected, line.TrimEnd('\r').ToString());

                if(current == null)
                    return null;
            }
            else if(current == null)
            {
                if(!line.TrimEnd('\r').IsEmpty)
                    return null;

                continue;
            }

            current.Append(line).Append('\n');
        }

        return TextOf(sections);
    }

    /// <summary>
    /// The builder a header's section goes into; a header seen again (a typechange, which git writes as a deletion and an
    /// addition) continues its section. Nothing for a header of no listed file.
    /// </summary>
    private static StringBuilder StartSection(Dictionary<string, StringBuilder> sections, HashSet<string> expected, string header)
    {
        if(!expected.Contains(header))
            return null;

        if(!sections.TryGetValue(header, out var section))
        {
            section = new StringBuilder();
            sections.Add(header, section);
        }

        return section;
    }

    private static Dictionary<string, string> TextOf(Dictionary<string, StringBuilder> sections)
    {
        var text = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var section in sections)
        {
            text.Add(section.Key, section.Value.ToString());
        }

        return text;
    }

    private static string HeaderOf(string path)
    {
        return FileHeaderPrefix + Quoted(SourcePrefix + path) + " " + Quoted(WorkingPrefix + path);
    }

    /// <summary>
    /// The name as git writes it in a patch header with <c>core.quotepath=false</c>: as it is, unless it holds a control
    /// character, a double quote or a backslash; then in double quotes, with those characters escaped as C does.
    /// </summary>
    private static string Quoted(string name)
    {
        if(!NeedsQuotes(name))
            return name;

        var quoted = new StringBuilder();

        quoted.Append('"');

        foreach(var character in name)
        {
            AppendQuoted(quoted, character);
        }

        quoted.Append('"');

        return quoted.ToString();
    }

    private static bool NeedsQuotes(string name)
    {
        foreach(var character in name)
        {
            if(IsQuoted(character))
                return true;
        }

        return false;
    }

    private static bool IsQuoted(char character)
    {
        return character < ' ' || character == '\u007f' || character == '"' || character == '\\';
    }

    private static void AppendQuoted(StringBuilder quoted, char character)
    {
        if(!IsQuoted(character))
        {
            quoted.Append(character);
        }
        else if(character == '"' || character == '\\')
        {
            quoted.Append('\\').Append(character);
        }
        else if(character >= '\a' && character <= '\r')
        {
            quoted.Append('\\').Append(EscapeLetters[character - '\a']);
        }
        else
        {
            quoted.Append('\\').Append(Convert.ToString((int)character, 8).PadLeft(3, '0'));
        }
    }

    /// <summary>
    /// What git sees in one tracked entry of <c>diff-files --raw</c>.
    /// </summary>
    private enum EntryStatus
    {
        Modified,
        Added,
        Deleted,
        TypeChanged,
        Unmerged,
        Other
    }

    /// <summary>
    /// One entry of <c>diff-files --raw -z</c>: <c>:mode mode blob blob status</c>, then the path.
    /// </summary>
    private sealed class RawEntry
    {
        private RawEntry(string sourceMode, string workingMode, EntryStatus status, string path)
        {
            SourceMode = sourceMode;
            WorkingMode = workingMode;
            Status = status;
            Path = path;
        }

        public string SourceMode { get; }

        public string WorkingMode { get; }

        public EntryStatus Status { get; }

        public string Path { get; }

        /// <summary>
        /// The entry the text describes; nothing when it is not an entry of the raw listing.
        /// </summary>
        public static RawEntry Read(ReadOnlySpan<char> meta, string path)
        {
            var remaining = meta.Slice(1);
            var sourceMode = TextPieces.TakeNext(ref remaining, ' ');
            var workingMode = TextPieces.TakeNext(ref remaining, ' ');

            TextPieces.TakeNext(ref remaining, ' ');
            TextPieces.TakeNext(ref remaining, ' ');

            if(remaining.IsEmpty || path.Length == 0)
                return null;

            return new RawEntry(sourceMode.ToString(), workingMode.ToString(), StatusOf(remaining[0]), path);
        }

        public bool Touches(string mode)
        {
            return string.CompareOrdinal(SourceMode, mode) == 0 || string.CompareOrdinal(WorkingMode, mode) == 0;
        }

        private static EntryStatus StatusOf(char letter)
        {
            if(letter == 'M')
                return EntryStatus.Modified;

            if(letter == 'A')
                return EntryStatus.Added;

            if(letter == 'D')
                return EntryStatus.Deleted;

            if(letter == 'T')
                return EntryStatus.TypeChanged;

            if(letter == 'U')
                return EntryStatus.Unmerged;

            return EntryStatus.Other;
        }
    }

    /// <summary>
    /// What the reading of the patches has found so far.
    /// </summary>
    private sealed class TrackedReading
    {
        public TrackedReading(Func<string, string> languageOf)
        {
            LanguageOf = languageOf;
        }

        public Func<string, string> LanguageOf { get; }

        public List<ChangedFile> Files { get; } = new List<ChangedFile>();

        /// <summary>
        /// The sources git wrote as binary, to be asked for once more as text.
        /// </summary>
        public List<RawEntry> NeedText { get; } = new List<RawEntry>();

        public Dictionary<string, string> Fingerprints { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public int BinaryNotRead { get; set; }

        public int LinksNotFollowed { get; set; }

        /// <summary>
        /// Why the reading failed; nothing while it has not.
        /// </summary>
        public string Failure { get; set; }

        public void Add(string path, ChangeStatus status, List<LineRange> lines, string section)
        {
            Files.Add(new ChangedFile
            {
                Path = path,
                Language = LanguageOf(path),
                Status = status,
                ChangedLines = lines
            });

            // git's patch of the file, its full blob names included: another change gives another digest
            if(section != null)
                Fingerprints[path] = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(section)));
        }

        public void AddWholeAddition(string path, string section)
        {
            Add(path, ChangeStatus.Added, new List<LineRange> { LineRange.ForWholeFile() }, section);
        }

        public List<string> Notes()
        {
            var notes = new List<string>();

            if(BinaryNotRead == 1)
            {
                notes.Add("1 changed binary file of no known language was not looked at.");
            }
            else if(BinaryNotRead > 1)
            {
                notes.Add($"{BinaryNotRead} changed binary files of no known language were not looked at.");
            }

            if(LinksNotFollowed == 1)
            {
                notes.Add("1 changed link was not followed.");
            }
            else if(LinksNotFollowed > 1)
            {
                notes.Add($"{LinksNotFollowed} changed links were not followed.");
            }

            return notes;
        }
    }
}