using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// A condition as the page holds it, to be turned into the conditions it stands for: the property, the comparison, whether it
/// is a list, its values, and whether it is a range.
/// </summary>
internal sealed class ConditionDraftsRequest
{
    public string PropertyName { get; init; }

    public Comparison Comparison { get; init; }

    public bool IsList { get; init; }

    public IReadOnlyList<string> Values { get; init; }

    public bool IsRange { get; init; }
}