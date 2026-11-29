using System;
using System.Collections.Generic;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Puts the layers of a repository file together: the shared files' rules in order, then the repository's own entries.
/// </summary>
/// <remarks>
/// A whole rule of the repository with the id of a shared rule replaces it where it stands; an on/off entry switches it.
/// An on/off entry for an id no shared file has leaves a note and nothing else, because a shared file may drop a rule.
/// </remarks>
internal static class RuleMerge
{
    public static RuleLayers Merge(IReadOnlyList<string> extends, IReadOnlyList<SharedRuleFile> sharedFiles, IReadOnlyList<RuleEntry> entries)
    {
        var rules = SharedRules(sharedFiles);
        var notes = new List<string>();
        var sharedFilesAreRead = sharedFiles.Count == extends.Count;

        foreach(var entry in entries)
        {
            var index = IndexOfRule(rules, entry.Id);

            if(!entry.IsSwitch)
            {
                Place(rules, index, entry.Rule);
            }
            else if(index >= 0)
            {
                rules[index] = rules[index].WithEnabled(entry.SwitchedOn);
            }
            else if(sharedFilesAreRead)
            {
                notes.Add($"commitfence.json switches {entry.Id} on or off, but no shared file has a rule with that id.");
            }
        }

        return new RuleLayers
        {
            Extends = extends,
            SharedFiles = sharedFiles,
            Entries = entries,
            Rules = rules,
            Notes = notes
        };
    }

    private static List<RuleDefinition> SharedRules(IReadOnlyList<SharedRuleFile> sharedFiles)
    {
        var rules = new List<RuleDefinition>();
        var owners = new Dictionary<string, SharedRuleFile>(StringComparer.Ordinal);

        foreach(var file in sharedFiles)
        {
            foreach(var rule in file.Rules)
            {
                if(owners.TryGetValue(rule.Id, out var first))
                    throw new SettingsException($"The rule id '{rule.Id}' is in two shared files: {first.FullPath} and {file.FullPath}.");

                owners[rule.Id] = file;
                rules.Add(rule);
            }
        }

        return rules;
    }

    private static int IndexOfRule(List<RuleDefinition> rules, string id)
    {
        for(var i = 0; i < rules.Count; i++)
        {
            if(string.CompareOrdinal(rules[i].Id, id) == 0)
                return i;
        }

        return -1;
    }

    private static void Place(List<RuleDefinition> rules, int index, RuleDefinition rule)
    {
        if(index >= 0)
        {
            rules[index] = rule;
        }
        else
        {
            rules.Add(rule);
        }
    }
}