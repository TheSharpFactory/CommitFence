using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Reads a file once for each way the build compiles it, because code switched by a condition on a symbol is different
/// code in each, and applies the syntax rules to every way.
/// </summary>
/// <remarks>
/// A finding is reported once: when it does not hold in every way, with the projects and frameworks it holds for.
/// </remarks>
internal static class ReadingRules
{
    /// <summary>
    /// The file read in each different way the builds compile it, or nothing when it does not parse with the symbols of
    /// some build (the failure is then recorded in the run).
    /// </summary>
    /// <remarks>
    /// The file is never read with no symbol here: a branch no build compiles is not code of the team's.
    /// </remarks>
    public static IReadOnlyList<ReadWay> Read(ILanguage language, CodeFile file, IReadOnlyList<FileReading> readings, ReviewRun run)
    {
        var ways = new List<ReadWay>();

        foreach(var group in GroupBySymbols(readings))
        {
            var artifacts = ReadWithSymbols(language, file, group[0], run);

            if(artifacts == null)
                return null;

            ways.Add(new ReadWay(group, artifacts));
        }

        return ways;
    }

    /// <summary>
    /// The findings of the syntax rules over every way the file was read.
    /// </summary>
    public static IReadOnlyList<Finding> Evaluate(IReadOnlyList<RuleDefinition> rules, ILanguage language, IReadOnlyList<ReadWay> ways)
    {
        var evaluated = new List<ReadingFindings>();

        foreach(var way in ways)
        {
            evaluated.Add(new ReadingFindings(way.Builds, SyntaxRules.Evaluate(rules, language, way.Artifacts)));
        }

        var buildCount = 0;

        foreach(var reading in evaluated)
        {
            buildCount += reading.Builds.Count;
        }

        if(buildCount == 0)
        {
            var all = new List<Finding>();

            foreach(var reading in evaluated)
            {
                all.AddRange(reading.Findings);
            }

            return all;
        }

        return Merge(evaluated, buildCount);
    }

    private static List<List<FileReading>> GroupBySymbols(IReadOnlyList<FileReading> readings)
    {
        var seenBuilds = new HashSet<ReadingBuildKey>();
        var bySymbols = new Dictionary<string, List<FileReading>>(StringComparer.Ordinal);
        var groups = new List<List<FileReading>>();

        foreach(var reading in readings)
        {
            if(!seenBuilds.Add(new ReadingBuildKey(reading.Project, reading.TargetFramework)))
                continue;

            var key = SymbolKey(reading);

            if(!bySymbols.TryGetValue(key, out var group))
            {
                group = new List<FileReading>();
                bySymbols.Add(key, group);
                groups.Add(group);
            }

            group.Add(reading);
        }

        return groups;
    }

    private static string SymbolKey(FileReading reading)
    {
        var sorted = new List<string>(reading.Symbols);

        StableSort.Sort(sorted, string.CompareOrdinal);

        return string.Join(";", sorted);
    }

    private static IReadOnlyList<Artifact> ReadWithSymbols(ILanguage language, CodeFile file, FileReading reading, ReviewRun run)
    {
        try
        {
            return language.Reader.Read(file, reading.Symbols);
        }
        catch(CodeReadException exception)
        {
            var place = !exception.Line.HasValue ? string.Empty : $" at line {exception.Line}, column {exception.Column}";

            run.AddCoverage(file.Path, CoverageStatus.Failed, $"does not parse as {reading.Project} ({reading.TargetFramework}) compiles it{place}: {exception.Message}");
            return null;
        }
    }

    private static List<Finding> Merge(List<ReadingFindings> evaluated, int buildCount)
    {
        var merged = new List<Finding>();

        foreach(var group in GroupFindings(evaluated))
        {
            var finding = group.Finding;

            if(group.Holders.Count != buildCount)
                finding = WithHolders(finding, group.Holders);

            merged.Add(finding);
        }

        return merged;
    }

    private static List<ReadingFindingGroup> GroupFindings(List<ReadingFindings> evaluated)
    {
        var byKey = new Dictionary<ReadingFindingKey, ReadingFindingGroup>();
        var groups = new List<ReadingFindingGroup>();

        foreach(var reading in evaluated)
        {
            foreach(var finding in reading.Findings)
            {
                var key = new ReadingFindingKey(finding.RuleId, finding.Line, finding.Column, finding.Message);

                if(!byKey.TryGetValue(key, out var group))
                {
                    group = new ReadingFindingGroup(finding);
                    byKey.Add(key, group);
                    groups.Add(group);
                }

                group.Holders.AddRange(reading.Builds);
            }
        }

        return groups;
    }

    private static Finding WithHolders(Finding finding, List<FileReading> holders)
    {
        var seenProjects = new HashSet<string>(StringComparer.Ordinal);
        var seenFrameworks = new HashSet<string>(StringComparer.Ordinal);
        var projects = new List<string>();
        var frameworks = new List<string>();

        foreach(var holder in holders)
        {
            if(seenProjects.Add(holder.Project))
                projects.Add(holder.Project);

            if(seenFrameworks.Add(holder.TargetFramework))
                frameworks.Add(holder.TargetFramework);
        }

        return finding.HoldingFor(string.Join(", ", projects), string.Join(", ", frameworks));
    }
}