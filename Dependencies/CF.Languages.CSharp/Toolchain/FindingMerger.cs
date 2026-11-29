using System;
using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The same finding from two target frameworks (or two projects that compile one file) is reported once, naming all of
/// them.
/// </summary>
internal static class FindingMerger
{
    public static IReadOnlyList<Finding> Merge(IReadOnlyList<Finding> findings)
    {
        var byKey = new Dictionary<FindingMergeKey, List<Finding>>();
        var groups = new List<List<Finding>>();

        foreach(var finding in findings)
        {
            var key = new FindingMergeKey(finding);

            if(!byKey.TryGetValue(key, out var group))
            {
                group = new List<Finding>();
                byKey[key] = group;
                groups.Add(group);
            }

            group.Add(finding);
        }

        var merged = new List<Finding>(groups.Count);

        foreach(var group in groups)
        {
            merged.Add(MergeGroup(group));
        }

        return merged;
    }

    private static Finding MergeGroup(List<Finding> group)
    {
        var first = group[0];
        var projects = new List<string>();
        var frameworks = new List<string>();
        var seenProjects = new HashSet<string>(StringComparer.Ordinal);
        var seenFrameworks = new HashSet<string>(StringComparer.Ordinal);

        // the lists keep the order in which the names were first seen; the sets answer whether a name was seen
        foreach(var finding in group)
        {
            if(finding.Project != null && seenProjects.Add(finding.Project))
                projects.Add(finding.Project);

            if(finding.TargetFramework != null && seenFrameworks.Add(finding.TargetFramework))
                frameworks.Add(finding.TargetFramework);
        }

        var joinedProjects = projects.Count == 0 ? null : string.Join(", ", projects);
        var joinedFrameworks = frameworks.Count == 0 ? null : string.Join(", ", frameworks);

        return first.HoldingFor(joinedProjects, joinedFrameworks);
    }
}