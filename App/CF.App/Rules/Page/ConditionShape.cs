using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// One condition as the page holds it: a property, a comparison and its values. A range, "at least" with "at most" on one property,
/// is one of these with both bounds as its two values.
/// </summary>
internal sealed class ConditionShape
{
    public string PropertyName { get; init; }

    public Comparison Comparison { get; init; }

    public bool IsList { get; init; }

    public IReadOnlyList<string> Values { get; init; }

    public bool IsRange { get; init; }
}