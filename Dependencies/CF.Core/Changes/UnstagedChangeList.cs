using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// What the working folder changed and is not staged, as git saw it in one discovery: the changed files, each once and in
/// ordinal order of its path, with the lines of each that changed, and what identifies the discovery so that a later one
/// can be compared with it. A discovery that failed, or found the index unmerged, holds no file: nothing of it may be
/// reviewed.
/// </summary>
/// <remarks>
/// <para>Each file is a <see cref="ChangedFile" /> whose path is relative to the top of the repository, written with forward
/// slashes. Its status is one of three:</para>
/// <list type="bullet">
/// <item><see cref="ChangeStatus.Modified" />: a tracked file whose text in the working folder differs from the index. Its
/// changed lines are the hunks and removal points of git's patch, at least one.</item>
/// <item><see cref="ChangeStatus.Added" />: a file git does not track and does not ignore, or an intent-to-add entry. Its
/// changed lines are exactly one <see cref="LineRange.ForWholeFile" />: the whole addition.</item>
/// <item><see cref="ChangeStatus.Deleted" />: a tracked file gone from the working folder. It has no changed lines and no
/// source to read.</item>
/// </list>
/// <para>A move is a deletion and an addition, never <see cref="ChangeStatus.Renamed" />. A change of mode alone, a timestamp
/// alone, an ignored file, a nested repository and a submodule are not files of the list.</para>
/// </remarks>
public sealed class UnstagedChangeList
{
    private static FrozenDictionary<string, string> NoFingerprints { get; } = FrozenDictionary<string, string>.Empty;

    private UnstagedChangeList(string failure, IReadOnlyList<string> unmergedPaths)
    {
        Failure = failure;
        UnmergedPaths = unmergedPaths;
        IndexIdentity = string.Empty;
        Files = Array.Empty<ChangedFile>();
        Notes = Array.Empty<string>();
        Fingerprints = NoFingerprints;
    }

    private UnstagedChangeList(string indexIdentity, IReadOnlyList<ChangedFile> files, FrozenDictionary<string, string> fingerprints, IReadOnlyList<string> notes)
    {
        Failure = string.Empty;
        UnmergedPaths = Array.Empty<string>();
        IndexIdentity = indexIdentity;
        Files = files;
        Notes = notes;
        Fingerprints = fingerprints;
    }

    /// <summary>Whether the discovery succeeded: git listed the changes and the index has no unresolved conflict.</summary>
    public bool Succeeded
    {
        get { return Failure.Length == 0; }
    }

    /// <summary>Whether the discovery succeeded and found nothing to review.</summary>
    public bool IsEmpty
    {
        get { return Succeeded && Files.Count == 0; }
    }

    /// <summary>
    /// Why the discovery failed, one plain sentence the person can act on; empty when it succeeded. A failed discovery makes
    /// the whole review incomplete before any file is read.
    /// </summary>
    public string Failure { get; }

    /// <summary>
    /// The paths the index holds unresolved conflicts for, relative to the top of the repository, in ordinal order; empty
    /// unless the discovery failed for them.
    /// </summary>
    public IReadOnlyList<string> UnmergedPaths { get; }

    /// <summary>
    /// What identifies the active index the discovery compared with, as the adapter measured it; empty when the discovery
    /// failed. Two discoveries with another identity did not compare with the same index.
    /// </summary>
    public string IndexIdentity { get; }

    /// <summary>The changed files, each once, in ordinal order of the path; empty when the discovery failed.</summary>
    public IReadOnlyList<ChangedFile> Files { get; }

    /// <summary>
    /// Plain sentences on what the discovery left out and why, such as a nested repository; the review is not incomplete for
    /// them.
    /// </summary>
    public IReadOnlyList<string> Notes { get; }

    private FrozenDictionary<string, string> Fingerprints { get; }

    /// <summary>
    /// What git's view of one file was in this discovery, such as a digest of its patch; two discoveries that give a path the
    /// same fingerprint saw the same change in it.
    /// </summary>
    /// <param name="path">The path of a file of the list.</param>
    /// <returns>The fingerprint of the file; empty when the adapter gave none or the path is not in the list.</returns>
    public string FingerprintOf(string path)
    {
        if(Fingerprints.TryGetValue(path, out var fingerprint))
            return fingerprint;

        return string.Empty;
    }

    /// <summary>
    /// The changes a discovery found. The files are put in ordinal order of their path and a path given again is left out,
    /// so the first entry of a path is the one kept.
    /// </summary>
    /// <param name="indexIdentity">What identifies the active index the discovery compared with.</param>
    /// <param name="files">The changed files, in any order.</param>
    /// <param name="fingerprints">The fingerprint of each file by its path; a file left out has an empty fingerprint.</param>
    /// <param name="notes">Plain sentences on what the discovery left out and why.</param>
    /// <returns>The list of a successful discovery.</returns>
    /// <exception cref="ArgumentException">A file breaks the shape the list promises: see the remarks of the class.</exception>
    public static UnstagedChangeList Found(string indexIdentity, IReadOnlyList<ChangedFile> files, IReadOnlyDictionary<string, string> fingerprints, IReadOnlyList<string> notes)
    {
        ArgumentNullException.ThrowIfNull(indexIdentity);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(fingerprints);
        ArgumentNullException.ThrowIfNull(notes);

        var ordered = new List<ChangedFile>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var file in files)
        {
            CheckShape(file);

            if(seen.Add(file.Path))
                ordered.Add(file);
        }

        ordered.Sort(CompareByPath);

        return new UnstagedChangeList(indexIdentity, ordered, KeepFingerprintsOf(ordered, fingerprints), CopyOf(notes));
    }

    /// <summary>
    /// A discovery that found the index unmerged: nothing may be reviewed until the conflicts are resolved.
    /// </summary>
    /// <param name="paths">The paths the index holds unresolved conflicts for, relative to the top of the repository.</param>
    /// <returns>The failed list, which names the paths.</returns>
    public static UnstagedChangeList Unmerged(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        if(paths.Count == 0)
            throw new ArgumentException("An unmerged index names at least one path.", nameof(paths));

        var ordered = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var path in paths)
        {
            if(seen.Add(path))
                ordered.Add(path);
        }

        ordered.Sort(StringComparer.Ordinal);

        var failure = $"the index has unresolved conflicts in {string.Join(", ", ordered)}; resolve them and review again";

        return new UnstagedChangeList(failure, ordered);
    }

    /// <summary>
    /// A discovery git could not complete: nothing may be reviewed.
    /// </summary>
    /// <param name="reason">Why, one plain sentence the person can act on.</param>
    /// <returns>The failed list.</returns>
    public static UnstagedChangeList Failed(string reason)
    {
        if(string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A failed discovery says why.", nameof(reason));

        return new UnstagedChangeList(reason, Array.Empty<string>());
    }

    /// <summary>
    /// Whether another discovery saw the same changes: both succeeded against the same index, with the same files, statuses,
    /// changed lines and fingerprints.
    /// </summary>
    /// <param name="other">The other discovery, such as one taken after the files were read.</param>
    /// <returns>True when the two discoveries agree.</returns>
    public bool IsConsistentWith(UnstagedChangeList other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if(!Succeeded || !other.Succeeded)
            return false;

        if(string.CompareOrdinal(IndexIdentity, other.IndexIdentity) != 0)
            return false;

        return PathsThatDifferFrom(other).Count == 0;
    }

    /// <summary>
    /// The paths whose change differs between this discovery and another: a path only one of them has, or one with another
    /// status, other changed lines or another fingerprint. The index identity is not compared here.
    /// </summary>
    /// <param name="other">The other discovery.</param>
    /// <returns>The paths that differ, in ordinal order, each once.</returns>
    public IReadOnlyList<string> PathsThatDifferFrom(UnstagedChangeList other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var differing = new List<string>();

        AddDifferences(this, other, differing);
        AddDifferences(other, this, differing);
        differing.Sort(StringComparer.Ordinal);

        return differing;
    }

    private static void AddDifferences(UnstagedChangeList from, UnstagedChangeList to, List<string> differing)
    {
        foreach(var file in from.Files)
        {
            if(!HasSameEntry(from, to, file) && !differing.Contains(file.Path))
                differing.Add(file.Path);
        }
    }

    private static bool HasSameEntry(UnstagedChangeList from, UnstagedChangeList to, ChangedFile file)
    {
        var match = to.Find(file.Path);

        if(match == null || !IsSameChange(file, match))
            return false;

        return string.CompareOrdinal(from.FingerprintOf(file.Path), to.FingerprintOf(file.Path)) == 0;
    }

    private ChangedFile Find(string path)
    {
        foreach(var file in Files)
        {
            if(string.CompareOrdinal(file.Path, path) == 0)
                return file;
        }

        return null;
    }

    private static bool IsSameChange(ChangedFile left, ChangedFile right)
    {
        if(left.Status != right.Status || left.ChangedLines.Count != right.ChangedLines.Count)
            return false;

        for(var i = 0; i < left.ChangedLines.Count; i++)
        {
            if(!IsSameRange(left.ChangedLines[i], right.ChangedLines[i]))
                return false;
        }

        return true;
    }

    private static bool IsSameRange(LineRange left, LineRange right)
    {
        return left.StartLine == right.StartLine && left.EndLine == right.EndLine && left.IsRemovalPoint == right.IsRemovalPoint;
    }

    private static List<string> CopyOf(IReadOnlyList<string> lines)
    {
        var copy = new List<string>(lines.Count);

        foreach(var line in lines)
        {
            copy.Add(line);
        }

        return copy;
    }

    private static int CompareByPath(ChangedFile left, ChangedFile right)
    {
        return string.CompareOrdinal(left.Path, right.Path);
    }

    private static FrozenDictionary<string, string> KeepFingerprintsOf(List<ChangedFile> files, IReadOnlyDictionary<string, string> fingerprints)
    {
        var kept = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var file in files)
        {
            if(fingerprints.TryGetValue(file.Path, out var fingerprint) && fingerprint != null)
                kept[file.Path] = fingerprint;
        }

        return kept.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static void CheckShape(ChangedFile file)
    {
        if(file == null)
            throw new ArgumentException("A changed file is missing.", nameof(file));

        CheckPath(file.Path);

        if(file.ChangedLines == null)
            throw new ArgumentException($"{file.Path} has no list of changed lines.", nameof(file));

        if(file.Status == ChangeStatus.Added)
        {
            CheckWholeAddition(file);
        }
        else if(file.Status == ChangeStatus.Modified)
        {
            CheckModification(file);
        }
        else if(file.Status == ChangeStatus.Deleted)
        {
            CheckDeletion(file);
        }
        else
        {
            throw new ArgumentException($"{file.Path} is {file.Status}; an unstaged change is added, modified or deleted.", nameof(file));
        }
    }

    private static void CheckPath(string path)
    {
        if(string.IsNullOrEmpty(path))
            throw new ArgumentException("A changed file has no path.", nameof(path));

        if(path.StartsWith('/') || path.EndsWith('/'))
            throw new ArgumentException($"{path} is not the path of a file relative to the top of the repository.", nameof(path));
    }

    private static void CheckWholeAddition(ChangedFile file)
    {
        if(file.ChangedLines.Count != 1 || !file.ChangedLines[0].IsWholeFile)
            throw new ArgumentException($"{file.Path} is added; its changed lines are the whole file.", nameof(file));
    }

    private static void CheckModification(ChangedFile file)
    {
        if(file.ChangedLines.Count == 0)
            throw new ArgumentException($"{file.Path} is modified; it names the lines git's patch changed.", nameof(file));

        foreach(var range in file.ChangedLines)
        {
            if(range.IsWholeFile)
                throw new ArgumentException($"{file.Path} is modified; its changed lines come from git's patch, never the whole file.", nameof(file));
        }
    }

    private static void CheckDeletion(ChangedFile file)
    {
        if(file.ChangedLines.Count != 0)
            throw new ArgumentException($"{file.Path} is deleted; it has no changed lines.", nameof(file));
    }
}