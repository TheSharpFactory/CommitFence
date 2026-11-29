using System;
using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Exemptions;

/// <summary>
/// Filters, searches, groups and summarizes exemption entries for the Exemptions screen.
/// </summary>
internal static class ExemptionRows
{
    public static IReadOnlyList<ExemptionEntry> ScanExemptions(ExemptionScan scan)
    {
        if(scan == null || scan.Exemptions == null)
            return Array.Empty<ExemptionEntry>();

        return scan.Exemptions;
    }

    public static List<ExemptionEntry> FilterEntries(IReadOnlyList<ExemptionEntry> all, ExemptionFilter filter, string filterRuleId)
    {
        var narrowed = new List<ExemptionEntry>();

        switch(filter)
        {
            case ExemptionFilter.WithoutReason:
                foreach(var entry in all)
                {
                    if(entry.IsFinding)
                        narrowed.Add(entry);
                }

                return narrowed;
            case ExemptionFilter.Rule:
                foreach(var entry in all)
                {
                    if(string.CompareOrdinal(entry.RuleId, filterRuleId) == 0)
                        narrowed.Add(entry);
                }

                return narrowed;
            case ExemptionFilter.None:
                foreach(var entry in all)
                {
                    narrowed.Add(entry);
                }

                return narrowed;
            default:
                throw new ArgumentOutOfRangeException(nameof(filter));
        }
    }

    public static List<ExemptionEntry> MatchingVisibleEntries(ExemptionCounts narrowed, string searchText)
    {
        var matching = new List<ExemptionEntry>();

        foreach(var file in narrowed.Files)
        {
            AddMatchingEntries(file, searchText, matching);
        }

        return matching;
    }

    public static List<ExemptionRowGroup> GroupRows(ExemptionFileGroup file)
    {
        var groups = new List<ExemptionRowGroup>();
        var byKey = new Dictionary<ExemptionRowKey, ExemptionRowGroup>();

        foreach(var entry in file.Exemptions)
        {
            var reason = string.IsNullOrWhiteSpace(entry.Reason) ? null : entry.Reason.Trim();
            var key = new ExemptionRowKey(entry.RuleId, reason, entry.IsFinding);

            if(!byKey.TryGetValue(key, out var group))
            {
                group = new ExemptionRowGroup(entry.RuleId);
                byKey[key] = group;
                groups.Add(group);
            }

            group.Entries.Add(entry);
        }

        return groups;
    }

    public static Dictionary<string, int> CountPerFile(IReadOnlyList<ExemptionFileGroup> files)
    {
        var counts = new Dictionary<string, int>(files.Count, StringComparer.Ordinal);

        foreach(var file in files)
        {
            counts[file.Path] = file.Exemptions.Count;
        }

        return counts;
    }

    public static bool HasRule(IReadOnlyList<ExemptionRuleCount> rules, string ruleId)
    {
        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.RuleId, ruleId) == 0)
                return true;
        }

        return false;
    }

    public static int MostRuleCount(IReadOnlyList<ExemptionRuleCount> rules)
    {
        if(rules.Count == 0)
            return 1;

        var most = rules[0].Count;

        for(var i = 1; i < rules.Count; i++)
        {
            if(rules[i].Count > most)
                most = rules[i].Count;
        }

        return most;
    }

    public static int? SharedExemptionCount(IReadOnlyList<ExemptionFileGroup> files, int startIndex)
    {
        var first = files[startIndex].Exemptions.Count;

        for(var i = startIndex + 1; i < files.Count; i++)
        {
            if(files[i].Exemptions.Count != first)
                return null;
        }

        return first;
    }

    private static void AddMatchingEntries(ExemptionFileGroup file, string searchText, List<ExemptionEntry> matching)
    {
        foreach(var group in GroupRows(file))
        {
            if(AnyEntryMatches(group.Entries, searchText))
                matching.AddRange(group.Entries);
        }
    }

    private static bool AnyEntryMatches(List<ExemptionEntry> entries, string searchText)
    {
        foreach(var entry in entries)
        {
            if(Matches(entry, searchText))
                return true;
        }

        return false;
    }

    private static bool Matches(ExemptionEntry entry, string searchText)
    {
        if(entry.RuleId.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            return true;

        if(entry.File.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            return true;

        return entry.Reason != null && entry.Reason.Contains(searchText, StringComparison.OrdinalIgnoreCase);
    }
}