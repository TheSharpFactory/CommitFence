using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Prompts;

/// <summary>
/// Looks up the source text and rule description of each finding from dictionaries supplied by the caller.
/// </summary>
internal sealed class DictionaryPromptLookup
{
    private readonly IReadOnlyDictionary<string, string> _sources;
    private readonly IReadOnlyDictionary<string, PromptRule> _rules;

    public DictionaryPromptLookup(IReadOnlyDictionary<string, string> sources, IReadOnlyDictionary<string, PromptRule> rules)
    {
        _sources = sources;
        _rules = rules;
    }

    public string SourceOf(Finding finding)
    {
        if(finding.File == null)
            return null;

        return _sources.GetValueOrDefault(finding.File);
    }

    public PromptRule RuleOf(Finding finding)
    {
        return _rules.GetValueOrDefault(finding.RuleId);
    }
}