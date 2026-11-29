using System;
using System.Collections.Generic;
using System.Linq;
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
        return result.Coverage.Where(entry => entry.Kind == CoverageKind.File).Select(entry => entry.What)
            .Concat(result.Findings.Where(finding => finding.File != null).Select(finding => finding.File))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// One row per file, the files with findings first in the order the page lists them (most findings first), then the others by
    /// path. A file whose findings all belong to rules the list is not showing keeps its place, marked as such.
    /// </summary>
    public static List<PanelFileViewModel> PanelRows(ReviewResult result, List<string> paths, IReadOnlyList<FileGroupViewModel> groups, Action<FileGroupViewModel> showFile)
    {
        var byPath = groups.Where(group => group.Path != NoFileGroup).ToDictionary(group => group.Path, StringComparer.Ordinal);
        var withFindings = result.Findings.Where(finding => finding.File != null).Select(finding => finding.File).ToHashSet(StringComparer.Ordinal);
        var failures = result.Coverage.Where(entry => entry.Kind != CoverageKind.Rule && entry.Status != CoverageStatus.Reviewed)
            .GroupBy(entry => entry.What, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Reason, StringComparer.Ordinal);
        var rank = groups.Select((group, index) => (group.Path, index)).Where(entry => entry.Path != NoFileGroup).ToDictionary(entry => entry.Path, entry => entry.index, StringComparer.Ordinal);

        return paths.Select(path =>
        {
            byPath.TryGetValue(path, out var group);
            return new PanelFileViewModel(new PanelFileParts
            {
                Path = path,
                Group = group,
                Show = showFile,
                NotReviewedReason = failures.GetValueOrDefault(path),
                HasOtherRulesFindings = group == null && withFindings.Contains(path)
            });
        }).OrderBy(file => file.Group == null ? int.MaxValue : rank[file.Path]).ToList();
    }

    public static int FilesOf(IReadOnlyList<FileGroupViewModel> groups)
    {
        return groups.Count(group => group.Path != NoFileGroup);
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