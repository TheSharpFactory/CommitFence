using System.Collections.Generic;

namespace CF.Core.Rules.Settings;

/// <summary>
/// The rules of a repository file in their layers: what <c>extends</c> names, the shared files read for it, the file's own
/// entries, the rules in effect once they are merged, and the notes the merge made.
/// </summary>
internal sealed class RuleLayers
{
    public IReadOnlyList<string> Extends { get; init; }

    public IReadOnlyList<SharedRuleFile> SharedFiles { get; init; }

    public IReadOnlyList<RuleEntry> Entries { get; init; }

    public IReadOnlyList<RuleDefinition> Rules { get; init; }

    public IReadOnlyList<string> Notes { get; init; }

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

        return new RuleLayers
        {
            Extends = System.Array.Empty<string>(),
            SharedFiles = System.Array.Empty<SharedRuleFile>(),
            Entries = entries,
            Rules = rules,
            Notes = System.Array.Empty<string>()
        };
    }
}