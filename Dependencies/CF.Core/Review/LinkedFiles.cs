using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;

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
    /// The note of a review that judged a file reached through a link under its own path: the entry through the link was left
    /// out because the entry of its own path covers it, or, in a whole review, was judged under its own path.
    /// </summary>
    public static string JudgedOnceNote { get; } = "A file reached through a link inside the folder under review was judged once, under its own path.";

    /// <summary>
    /// Why a file behind a link that leads outside, or whose end cannot be read, is not judged, or why a file with an entry
    /// on the way that cannot be read is not read; nothing for any other.
    /// </summary>
    /// <param name="answer">Where the path of the file ends.</param>
    /// <param name="folder">The folder the answer's link is relative to, as the review names it: empty, or ending in <c>/</c>.</param>
    /// <returns>The reason, or nothing when the file can be judged.</returns>
    public static string NotJudgedReason(LinkedPath answer, string folder)
    {
        if(answer.ReadError != null)
            return "cannot be read: " + answer.ReadError;

        if(answer.Kind == LinkKind.Outside)
            return "not judged: it lies behind the link " + folder + answer.Link + ", which leads outside the folder under review";

        if(answer.Kind == LinkKind.Unknown)
            return "not judged: it lies behind the link " + folder + answer.Link + ", and where that link leads cannot be read";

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
    /// or whose end cannot be read, is said as not judged. An entry behind a link that ends inside: in a whole review, whose
    /// content is the working folder, it is judged once under its real path, left out when that path is judged already;
    /// in any other review it is left out when the entry of its own path is in the change set with the same content and
    /// the same changed lines, and judged as its own entry otherwise. An entry behind a link that ends inside, in a folder
    /// the exclusions leave out, is not judged; only how many are is said.
    /// </summary>
    /// <param name="tree">The tree under review.</param>
    /// <param name="files">The files to judge, those of the folders left out already dropped.</param>
    /// <param name="run">The run that is told what is not judged.</param>
    /// <param name="exclusions">The folders whose files are not judged, compared with the real path; null for none.</param>
    public List<ChangedFile> ToJudge(TreeUnderReview tree, IReadOnlyList<ChangedFile> files, ReviewRun run, FolderExclusions exclusions)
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
        var takenRealPaths = new HashSet<string>(PathComparer());
        var throughLink = false;
        var excluded = 0;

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
                run.AddCoverage(file.Path, CoverageStatus.Failed, NotJudgedReason(answer, reviewedFolder));
                continue;
            }

            var realPath = reviewedFolder + answer.RealPath;

            // the file the link leads to lies in a folder the review leaves out: it is not judged under either path
            if(exclusions != null && exclusions.ExcludesFile(realPath))
            {
                excluded++;
                continue;
            }

            if(tree.ChangeSet.IsWholeReview)
            {
                // the path git gives the entry carries no content of its own here: the file is the one at its real path
                if(byPath.ContainsKey(realPath) || !takenRealPaths.Add(realPath))
                {
                    throughLink = true;
                    continue;
                }

                judged.Add(UnderRealPath(file, realPath));
                throughLink = true;
                continue;
            }

            if(IsCoveredByItsOwnPath(tree, file, byPath, realPath))
            {
                throughLink = true;
                continue;
            }

            judged.Add(file);
        }

        if(throughLink)
            run.AddNote(JudgedOnceNote);

        if(excluded > 0)
            run.AddNote(DescribeExcludedThroughLinks(excluded));

        return judged;
    }

    private static string DescribeExcludedThroughLinks(int count)
    {
        if(count == 1)
            return "1 file excluded through a link to an excluded folder.";

        return $"{count} files excluded through links to excluded folders.";
    }

    private static ChangedFile UnderRealPath(ChangedFile file, string realPath)
    {
        return new ChangedFile
        {
            Path = realPath,
            PreviousPath = file.PreviousPath,
            Language = file.Language,
            Status = file.Status,
            ChangedLines = file.ChangedLines
        };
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