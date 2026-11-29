using System.Collections.Generic;

namespace CF.Core.Rules.Settings;

/// <summary>
/// The rules of a repository file in their layers: what <c>extends</c> names, the shared files read for it, the file's own
/// entries, the rules in effect once they are merged, and the notes the merge made.
/// </summary>
internal sealed class RuleLayers
{
    public RuleLayers(IReadOnlyList<string> extends, IReadOnlyList<SharedRuleFile> sharedFiles, IReadOnlyList<RuleEntry> entries, IReadOnlyList<RuleDefinition> rules, IReadOnlyList<string> notes)
    {
        Extends = extends;
        SharedFiles = sharedFiles;
        Entries = entries;
        Rules = rules;
        Notes = notes;
    }

    public IReadOnlyList<string> Extends { get; }

    public IReadOnlyList<SharedRuleFile> SharedFiles { get; }

    public IReadOnlyList<RuleEntry> Entries { get; }

    public IReadOnlyList<RuleDefinition> Rules { get; }

    public IReadOnlyList<string> Notes { get; }

    /// <summary>
    /// Layers of a file that extends nothing: every entry is a whole rule and the rules in effect are those.
    /// </summary>
    public static RuleLayers Local(IReadOnlyList<RuleDefinition> rules)
    {
        var entries = new List<RuleEntry>();

        foreach(var rule in rules)
        {
            entries.Add(RuleEntry.ForRule(rule));
        }

        return new RuleLayers(System.Array.Empty<string>(), System.Array.Empty<SharedRuleFile>(), entries, rules, System.Array.Empty<string>());
    }
}