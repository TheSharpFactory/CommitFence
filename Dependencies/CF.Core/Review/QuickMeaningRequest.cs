using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// What the judging of meaning without a build works on: the active rules, the changed sources already read, and the
/// languages.
/// </summary>
internal sealed class QuickMeaningRequest
{
    public IReadOnlyList<RuleDefinition> Rules { get; init; }

    public IReadOnlyList<ReadSource> Sources { get; init; }

    public IReadOnlyList<ILanguage> Languages { get; init; }
}