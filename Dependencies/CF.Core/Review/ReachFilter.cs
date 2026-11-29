using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>
/// Keeps the findings on artifacts the change touched: code nobody touched is never
/// reported.
/// </summary>
/// <remarks>
/// A finding the build gives with no reach (no place in a file) is kept when it names no file (it belongs to a project
/// under review), when it is a compile error (the project does not build, wherever the error lies), or when it names a
/// file of the change. A rule finding with no place on a file the change does not hold is an old breach: it is dropped.
/// </remarks>
internal static class ReachFilter
{
    public static IReadOnlyList<Finding> Keep(IReadOnlyList<Finding> findings, ChangedFile file)
    {
        var kept = new List<Finding>();

        foreach(var finding in findings)
        {
            if(IsTouched(finding, file))
                kept.Add(finding);
        }

        return kept;
    }

    public static IReadOnlyList<Finding> Keep(IReadOnlyList<Finding> findings, IReadOnlyList<ChangedFile> changedFiles)
    {
        var kept = new List<Finding>();

        foreach(var finding in findings)
        {
            if(IsKept(finding, changedFiles))
                kept.Add(finding);
        }

        return kept;
    }

    /// <summary>
    /// Whether the path is one of the files of the change set, by the rule of this class for how a compiler names a
    /// file. The structure review needs it to keep the violations of a whole review to the files it reviews.
    /// </summary>
    public static bool Holds(ChangeSet changeSet, string path)
    {
        return FindFile(path, changeSet.Files) != null;
    }

    private static bool IsKept(Finding finding, IReadOnlyList<ChangedFile> changedFiles)
    {
        var file = FindFile(finding.File, changedFiles);

        if(finding.Reach == null)
            return finding.File == null || file != null || finding.IsCompileError;

        return file != null && IsTouched(finding, file);
    }

    public static ChangedFile FindFile(string path, IReadOnlyList<ChangedFile> changedFiles)
    {
        var match = FindExactly(path, changedFiles);

        return match == null ? FindByTheOnlySpellingThatDiffersInCase(path, changedFiles) : match;
    }

    private static ChangedFile FindExactly(string path, IReadOnlyList<ChangedFile> changedFiles)
    {
        foreach(var candidate in changedFiles)
        {
            if(string.CompareOrdinal(candidate.Path, path) == 0)
                return candidate;
        }

        return null;
    }

    /// <summary>
    /// A compiler can name a file in another case than git does (a project that lists <c>program.cs</c> for git's
    /// <c>Program.cs</c>).
    /// </summary>
    /// <remarks>
    /// Such a finding is still matched, but only when one changed file answers to the name: two files that differ by
    /// case alone never share their changed lines.
    /// </remarks>
    private static ChangedFile FindByTheOnlySpellingThatDiffersInCase(string path, IReadOnlyList<ChangedFile> changedFiles)
    {
        var match = (ChangedFile)null;

        foreach(var candidate in changedFiles)
        {
            if(!string.Equals(candidate.Path, path, StringComparison.OrdinalIgnoreCase))
                continue;

            if(match != null)
                return null;

            match = candidate;
        }

        return match;
    }

    private static bool IsTouched(Finding finding, ChangedFile file)
    {
        if(finding.Reach == null)
            return true;

        if(finding.Reach.IsWholeFile && (file.Status == ChangeStatus.Added || file.Status == ChangeStatus.Renamed))
            return true;

        foreach(var range in file.ChangedLines)
        {
            if(Touches(range, finding.Reach))
                return true;
        }

        return false;
    }

    private static bool Touches(LineRange range, ArtifactReach reach)
    {
        if(reach.IsWholeFile || range.Touches(reach.Own.StartLine, reach.Own.EndLine))
            return true;

        foreach(var span in reach.DependsOn)
        {
            if(range.Touches(span.StartLine, span.EndLine))
                return true;
        }

        return reach.Documentation != null && range.TouchesDocumentation(reach.Documentation.StartLine, reach.Documentation.EndLine);
    }
}