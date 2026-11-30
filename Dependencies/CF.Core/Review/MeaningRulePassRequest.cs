using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// What the pass of the rules that need meaning works on: the rules, the changed sources, the languages' answers about
/// the tree and the languages.
/// </summary>
internal sealed class MeaningRulePassRequest
{
    public IReadOnlyList<RuleDefinition> Rules { get; init; }

    public IReadOnlyList<ReadSource> Sources { get; init; }

    public IReadOnlyList<LanguageAnswers> Answers { get; init; }

    public IReadOnlyList<ILanguage> Languages { get; init; }

    /// <summary>Whether the answers were read with no build, so a gap in them is not a build that failed.</summary>
    public bool WithoutBuild { get; init; }
}