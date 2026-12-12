using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// The files of a review as the page lists them: their paths, one row of the panel for each, and the lines that count them.
/// </summary>
internal static class ReviewFileRows
{
    /// <summary>The group of the findings that name no file.</summary>
    public static string NoFileGroup { get; } = "(no file)";

    /// <summary>
    /// The files of a review: those it covered and those with findings that name a path. A finding with no file belongs to the
    /// findings alone.
    /// </summary>
    public static List<string> FilePaths(ReviewResult result)
    {
        var paths = FindingPaths(result);

        foreach(var entry in result.Coverage)
        {
            if(IsFileEntry(result, entry))
                paths.Add(entry.What);
        }

        var ordered = new List<string>(paths);

        StableSort.Sort(ordered, string.CompareOrdinal);

        return ordered;
    }

    /// <summary>
    /// One row per file, the files with findings first in the order the page lists them (most findings first), then the others by
    /// path. A file whose findings all belong to rules the list is not showing keeps its place, marked as such. When one row says
    /// "new", every row keeps the column of that note.
    /// </summary>
    public static List<PanelFileViewModel> PanelRows(ReviewResult result, List<string> paths, IReadOnlyList<FileGroupViewModel> groups, Action<FileGroupViewModel> showFile)
    {
        var rank = GroupRanks(groups);
        var withFindings = FindingPaths(result);
        var failures = FailureReasons(result);
        var reservesStatus = HasNewFile(result, paths);
        var saysNotChecked = IsUnstagedReview(result);
        var rows = new List<PanelFileViewModel>(paths.Count);

        foreach(var path in paths)
        {
            var group = rank.TryGetValue(path, out var index) ? groups[index] : null;

            rows.Add(new PanelFileViewModel(new PanelFileParts
            {
                Path = path,
                Group = group,
                Show = showFile,
                NotReviewedReason = failures.GetValueOrDefault(path),
                HasOtherRulesFindings = group == null && withFindings.Contains(path),
                IsNew = IsNewFile(result, path),
                ReservesStatus = reservesStatus,
                SaysNotChecked = saysNotChecked
            }));
        }

        var order = new PanelFileOrder(rank);

        StableSort.Sort(rows, order.Compare);

        return rows;
    }

    /// <summary>
    /// Whether a coverage entry names a file of the review. In a review of the unstaged changes the entry its scope failed with is
    /// not a file: it is told by the mark Core gave it, never by its name, so a file of the same name stays a file. The other
    /// reviews list their entries as they always did.
    /// </summary>
    public static bool IsFileEntry(ReviewResult result, Coverage entry)
    {
        if(entry.Kind != CoverageKind.File)
            return false;

        return !IsUnstagedReview(result) || !entry.IsReviewScope;
    }

    /// <summary>
    /// Whether the result is of a review of the unstaged changes, as Core records on every such result.
    /// </summary>
    public static bool IsUnstagedReview(ReviewResult result)
    {
        return result.Scope.HasValue && result.Scope.Value == ScopeKind.Unstaged;
    }

    /// <summary>
    /// Whether a file of the panel says "new": only in a review of the unstaged changes, for a file its discovery found added.
    /// </summary>
    private static bool IsNewFile(ReviewResult result, string path)
    {
        return IsUnstagedReview(result) && result.IsAddedFile(path);
    }

    private static bool HasNewFile(ReviewResult result, List<string> paths)
    {
        foreach(var path in paths)
        {
            if(IsNewFile(result, path))
                return true;
        }

        return false;
    }

    private static Dictionary<string, int> GroupRanks(IReadOnlyList<FileGroupViewModel> groups)
    {
        var rank = new Dictionary<string, int>(StringComparer.Ordinal);

        for(var i = 0; i < groups.Count; i++)
        {
            var path = groups[i].Path;

            if(string.CompareOrdinal(path, NoFileGroup) != 0)
                rank.Add(path, i);
        }

        return rank;
    }

    private static HashSet<string> FindingPaths(ReviewResult result)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);

        foreach(var finding in result.Findings)
        {
            if(finding.File != null)
                paths.Add(finding.File);
        }

        return paths;
    }

    /// <summary>
    /// Why each file was not reviewed, by path. In a review of the unstaged changes the failure of its scope names no file, and each
    /// reason is the sentence the list of reasons shows for that file.
    /// </summary>
    private static Dictionary<string, string> FailureReasons(ReviewResult result)
    {
        var failures = new Dictionary<string, string>(StringComparer.Ordinal);
        var unstaged = IsUnstagedReview(result);

        foreach(var entry in result.Coverage)
        {
            if(entry.Kind == CoverageKind.Rule || entry.Status == CoverageStatus.Reviewed)
                continue;

            if(!unstaged)
            {
                failures.TryAdd(entry.What, entry.Reason);
                continue;
            }

            if(!entry.IsReviewScope)
                failures.TryAdd(entry.What, ReasonViewModel.CheckedBody(entry.Reason));
        }

        return failures;
    }

    public static int FilesOf(IReadOnlyList<FileGroupViewModel> groups)
    {
        var count = 0;

        foreach(var group in groups)
        {
            if(string.CompareOrdinal(group.Path, NoFileGroup) != 0)
                count++;
        }

        return count;
    }

    public static string FilesWithFindingsLine(List<FileGroupViewModel> groups)
    {
        var files = FilesOf(groups);
        var fileLine = files == 1 ? "1 file with findings" : $"{files} files with findings, most findings first";

        if(files == groups.Count)
            return fileLine;

        return files == 0 ? "Findings with no file" : fileLine + ", and findings with no file";
    }
}