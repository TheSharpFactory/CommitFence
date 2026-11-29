using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Collections;

namespace CF.Core.Services;

/// <summary>
/// Counts and groups a list of exemptions: by file (the file with the most first), by rule, and the sentences about them. The screen
/// and the command both use it, so they say the same.
/// </summary>
public sealed class ExemptionCounts
{
    /// <summary>Counts the exemptions.</summary>
    /// <param name="exemptions">The exemptions from the scanned files.</param>
    public ExemptionCounts(IReadOnlyList<ExemptionEntry> exemptions)
    {
        Exemptions = exemptions;
        Files = ByFile(exemptions);
        Rules = ByRule(exemptions);
    }

    private static List<ExemptionFileGroup> ByFile(IReadOnlyList<ExemptionEntry> exemptions)
    {
        var files = new List<ExemptionFileGroup>();

        foreach(var group in GroupEntries(exemptions, false))
        {
            StableSort.Sort(group.Entries, CompareLines);
            files.Add(new ExemptionFileGroup(group.Name, group.Entries));
        }

        StableSort.Sort(files, CompareFiles);

        return files;
    }

    private static List<ExemptionRuleCount> ByRule(IReadOnlyList<ExemptionEntry> exemptions)
    {
        var rules = new List<ExemptionRuleCount>();

        foreach(var group in GroupEntries(exemptions, true))
        {
            rules.Add(new ExemptionRuleCount(group.Name, group.Entries.Count, CountWithoutReason(group.Entries)));
        }

        StableSort.Sort(rules, CompareRules);

        return rules;
    }

    private static List<ExemptionGroup> GroupEntries(IReadOnlyList<ExemptionEntry> exemptions, bool byRule)
    {
        var named = new Dictionary<string, ExemptionGroup>(StringComparer.Ordinal);
        var ordered = new List<ExemptionGroup>();
        var unnamed = (ExemptionGroup)null;

        foreach(var entry in exemptions)
        {
            var name = byRule ? entry.RuleId : entry.File;

            if(name == null)
            {
                if(unnamed == null)
                {
                    unnamed = new ExemptionGroup(null);
                    ordered.Add(unnamed);
                }

                unnamed.Entries.Add(entry);
                continue;
            }

            if(!named.TryGetValue(name, out var group))
            {
                group = new ExemptionGroup(name);
                named.Add(name, group);
                ordered.Add(group);
            }

            group.Entries.Add(entry);
        }

        return ordered;
    }

    private static int CompareLines(ExemptionEntry left, ExemptionEntry right)
    {
        return left.Line.CompareTo(right.Line);
    }

    private static int CompareFiles(ExemptionFileGroup left, ExemptionFileGroup right)
    {
        var byCount = right.Exemptions.Count.CompareTo(left.Exemptions.Count);

        if(byCount != 0)
            return byCount;

        return string.CompareOrdinal(left.Path, right.Path);
    }

    private static int CompareRules(ExemptionRuleCount left, ExemptionRuleCount right)
    {
        var byCount = right.Count.CompareTo(left.Count);

        if(byCount != 0)
            return byCount;

        // Display groups sort together when rule identifiers differ only in case.
        return string.Compare(left.RuleId, right.RuleId, StringComparison.OrdinalIgnoreCase);
    }

    private static int CountWithoutReason(IReadOnlyList<ExemptionEntry> exemptions)
    {
        var count = 0;

        foreach(var entry in exemptions)
        {
            if(entry.IsFinding)
                count++;
        }

        return count;
    }

    /// <summary>The exemptions counted.</summary>
    public IReadOnlyList<ExemptionEntry> Exemptions { get; }

    /// <summary>The files, the one with the most exemptions first, equal ones by path.</summary>
    public IReadOnlyList<ExemptionFileGroup> Files { get; }

    /// <summary>The rules, the one named most often first.</summary>
    public IReadOnlyList<ExemptionRuleCount> Rules { get; }

    /// <summary>How many exemptions there are: one for each rule a line names.</summary>
    public int Entries
    {
        get { return Exemptions.Count; }
    }

    /// <summary>How many lines set a rule aside: one line that names two rules counts once.</summary>
    public int Lines
    {
        get { return LinesOf(Exemptions); }
    }

    /// <summary>How many of them are findings: an allow comment with no reason.</summary>
    public int WithoutReason
    {
        get { return CountWithoutReason(Exemptions); }
    }

    /// <summary>"28 lines set 8 rules aside, in 17 files" ("1 line sets 1 rule aside, in 1 file").</summary>
    public string Summary
    {
        get
        {
            var verb = Lines == 1 ? "sets" : "set";

            return $"{Number(Lines)} {Plural(Lines, "line")} {verb} {Number(Rules.Count)} {Plural(Rules.Count, "rule")} aside, in {Number(Files.Count)} {Plural(Files.Count, "file")}";
        }
    }

    /// <summary>"7 lines set TEAM010 aside, in 3 files": the summary while one rule is chosen.</summary>
    /// <param name="ruleId">The rule identifier to name in the summary.</param>
    /// <returns>The number of affected lines and files for the selected rule.</returns>
    public string SummaryOfRule(string ruleId)
    {
        var verb = Lines == 1 ? "sets" : "set";

        return $"{Number(Lines)} {Plural(Lines, "line")} {verb} {ruleId} aside, in {Number(Files.Count)} {Plural(Files.Count, "file")}";
    }

    /// <summary>"2 have no reason" ("1 has no reason"); empty when every one gives a reason.</summary>
    public string WithoutReasonButton
    {
        get
        {
            var count = WithoutReason;

            return count == 0 ? string.Empty : $"{Number(count)} {(count == 1 ? "has" : "have")} no reason";
        }
    }

    /// <summary>"2 exemptions have no reason" ("1 exemption has no reason"): the summary of the view of them alone.</summary>
    public string WithoutReasonSummary
    {
        get
        {
            var count = WithoutReason;

            return $"{Number(count)} {Plural(count, "exemption")} {(count == 1 ? "has" : "have")} no reason";
        }
    }

    /// <summary>
    /// "7 lines set it aside, 5 of them in Dependencies/CF.Adapters/Updates." for the exemptions of one rule, with the deepest folder
    /// that holds more than half of them named when there is one. The subject is "it" or "this rule".
    /// </summary>
    /// <param name="ofOneRule">The exemptions for the selected rule.</param>
    /// <param name="subject">The words referring to the rule in the sentence.</param>
    /// <param name="namesFolder">Whether the summary can name a majority folder.</param>
    /// <returns>The summary of where the rule is set aside.</returns>
    public static string SetAside(IReadOnlyList<ExemptionEntry> ofOneRule, string subject, bool namesFolder = true)
    {
        var count = LinesOf(ofOneRule);
        var sentence = $"{Number(count)} {Plural(count, "line")} {(count == 1 ? "sets" : "set")} {subject} aside";
        var folder = namesFolder && count > 1 ? DeepestMajorityFolder(ofOneRule) : null;

        if(folder == null)
            return sentence + ".";

        var inside = LinesOf(ofOneRule, folder + "/");
        var of = inside == count ? "all of them" : $"{Number(inside)} of them";

        return $"{sentence}, {of} in {folder}.";
    }

    /// <summary>
    /// The deepest folder that holds more than half of the exemptions, as a path with forward slashes; null when no folder does.
    /// </summary>
    /// <param name="exemptions">The exemptions to count in each folder.</param>
    /// <returns>The deepest folder containing more than half of the exemptions, or null if none qualifies.</returns>
    public static string DeepestMajorityFolder(IReadOnlyList<ExemptionEntry> exemptions)
    {
        var holding = new Dictionary<string, int>(StringComparer.Ordinal);
        var paths = new List<string>();

        foreach(var entry in exemptions)
        {
            foreach(var folder in FoldersAbove(entry.File))
            {
                if(!holding.TryGetValue(folder, out var count))
                    paths.Add(folder);

                holding[folder] = count + 1;
            }
        }

        var majority = new List<ExemptionFolderCount>();

        foreach(var path in paths)
        {
            var count = holding[path];

            if(count * 2 > exemptions.Count)
                majority.Add(new ExemptionFolderCount(path, count, FolderDepth(path)));
        }

        StableSort.Sort(majority, CompareFolders);

        return majority.Count == 0 ? null : majority[0].Path;
    }

    private static int CompareFolders(ExemptionFolderCount left, ExemptionFolderCount right)
    {
        var byDepth = right.Depth.CompareTo(left.Depth);

        if(byDepth != 0)
            return byDepth;

        var byCount = right.Count.CompareTo(left.Count);

        if(byCount != 0)
            return byCount;

        return string.CompareOrdinal(left.Path, right.Path);
    }

    private static int FolderDepth(string path)
    {
        var depth = 0;

        foreach(var character in path)
        {
            if(character == '/')
                depth++;
        }

        return depth;
    }

    /// <summary>The folders that hold a file, from the top: "a", "a/b" for "a/b/c.cs".</summary>
    private static List<string> FoldersAbove(string path)
    {
        var text = path.AsSpan();
        var folders = new List<string>();
        var at = text.IndexOf('/');

        while(at > 0)
        {
            folders.Add(text.Slice(0, at).ToString());

            var next = text.Slice(at + 1).IndexOf('/');

            if(next < 0)
                break;

            at += next + 1;
        }

        return folders;
    }

    private static int LinesOf(IReadOnlyList<ExemptionEntry> exemptions, string prefix = null)
    {
        var lines = new HashSet<ExemptionLine>();

        foreach(var entry in exemptions)
        {
            if(prefix == null || entry.File.StartsWith(prefix, StringComparison.Ordinal))
                lines.Add(new ExemptionLine(entry.File, entry.Line));
        }

        return lines.Count;
    }

    private static string Number(int count)
    {
        return count.ToString(CultureInfo.InvariantCulture);
    }

    private static string Plural(int count, string word)
    {
        return count == 1 ? word : word + "s";
    }
}