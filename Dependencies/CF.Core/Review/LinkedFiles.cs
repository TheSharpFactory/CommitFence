using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// Which files of a change set are judged when some of them lie behind a symbolic link or a junction. The path git gives
/// an entry is never replaced: an entry is left out only when the entry of its own path is judged with the same content
/// and the same changed lines, and a file behind a link that leads outside the folder under review is never opened.
/// </summary>
internal sealed class LinkedFiles
{
    private readonly IFileSystem _fileSystem;
    private readonly IGit _git;

    public LinkedFiles(IFileSystem fileSystem, IGit git)
    {
        _fileSystem = fileSystem;
        _git = git;
    }

    /// <summary>
    /// The note of a review that left out an entry reached through a link, because the entry of its own path covers it.
    /// </summary>
    public static string JudgedOnceNote { get; } = "A file reached through a link inside the folder under review was judged once, under its own path.";

    /// <summary>
    /// Why a file behind a link that leads outside, or whose end cannot be read, is not judged; nothing for any other.
    /// </summary>
    /// <param name="kind">Where the link of the file ends.</param>
    /// <param name="link">The link, as the review names it.</param>
    /// <returns>The reason, or nothing when the file can be judged.</returns>
    public static string NotJudgedReason(LinkKind kind, string link)
    {
        if(kind == LinkKind.Outside)
            return "not judged: it lies behind the link " + link + ", which leads outside the folder under review";

        if(kind == LinkKind.Unknown)
            return "not judged: it lies behind the link " + link + ", and where that link leads cannot be read";

        return null;
    }

    /// <summary>
    /// Compares paths the way the file system of this machine tells them apart: without regard to case on Windows.
    /// </summary>
    public static StringComparer PathComparer()
    {
        if(OperatingSystem.IsWindows())
            return StringComparer.OrdinalIgnoreCase;

        return StringComparer.Ordinal;
    }

    /// <summary>
    /// The files of the tree to judge, in their order. A file behind a link that leads outside the folder under review,
    /// or whose end cannot be read, is said as not judged; an entry behind a link that ends inside is left out when the
    /// entry of its own path is in the change set with the same content and the same changed lines.
    /// </summary>
    public List<ChangedFile> ToJudge(TreeUnderReview tree, IReadOnlyList<ChangedFile> files, ReviewRun run)
    {
        var judged = new List<ChangedFile>(files.Count);

        if(_fileSystem == null || files.Count == 0)
        {
            judged.AddRange(files);

            return judged;
        }

        // the folder under review is the folder a whole review was asked for, or else the working folder
        var wholeFolder = tree.ChangeSet.WholeFolder;
        var reviewedFolder = string.IsNullOrEmpty(wholeFolder) ? string.Empty : wholeFolder + "/";
        var answers = _fileSystem.FollowLinks(Path.Combine(tree.Folder, reviewedFolder), FullPathsOf(tree, files));
        var byPath = ByPath(files);
        var leftOut = false;

        for(var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var answer = answers[i];

            if(answer.Kind == LinkKind.None)
            {
                judged.Add(file);
                continue;
            }

            if(answer.Kind != LinkKind.Inside)
            {
                run.AddCoverage(file.Path, CoverageStatus.Failed, NotJudgedReason(answer.Kind, reviewedFolder + answer.Link));
                continue;
            }

            if(IsCoveredByItsOwnPath(tree, file, byPath, reviewedFolder + answer.RealPath))
            {
                leftOut = true;
                continue;
            }

            judged.Add(file);
        }

        if(leftOut)
            run.AddNote(JudgedOnceNote);

        return judged;
    }

    private static List<string> FullPathsOf(TreeUnderReview tree, IReadOnlyList<ChangedFile> files)
    {
        var paths = new List<string>(files.Count);

        foreach(var file in files)
        {
            paths.Add(Path.Combine(tree.Folder, file.Path));
        }

        return paths;
    }

    private static Dictionary<string, ChangedFile> ByPath(IReadOnlyList<ChangedFile> files)
    {
        var byPath = new Dictionary<string, ChangedFile>(PathComparer());

        foreach(var file in files)
        {
            byPath[file.Path] = file;
        }

        return byPath;
    }

    /// <summary>
    /// Whether the entry of the file's own path is in the change set and gives the same judgment: the same changed lines
    /// and the same content in the tree under review.
    /// </summary>
    private bool IsCoveredByItsOwnPath(TreeUnderReview tree, ChangedFile file, Dictionary<string, ChangedFile> byPath, string realPath)
    {
        if(!byPath.TryGetValue(realPath, out var own))
            return false;

        if(!SameLines(file.ChangedLines, own.ChangedLines))
            return false;

        var repository = tree.Repository;
        var treeId = tree.ChangeSet.Tree;
        var text = _git.ReadFile(repository, treeId, file.Path);
        var ownText = _git.ReadFile(repository, treeId, own.Path);

        return text != null && ownText != null && string.Equals(text, ownText, StringComparison.Ordinal);
    }

    private static bool SameLines(IReadOnlyList<LineRange> lines, IReadOnlyList<LineRange> otherLines)
    {
        if(lines == null || otherLines == null)
            return lines == otherLines;

        if(lines.Count != otherLines.Count)
            return false;

        for(var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var other = otherLines[i];
            var same = line.StartLine == other.StartLine && line.EndLine == other.EndLine && line.IsRemovalPoint == other.IsRemovalPoint;

            if(!same)
                return false;
        }

        return true;
    }
}