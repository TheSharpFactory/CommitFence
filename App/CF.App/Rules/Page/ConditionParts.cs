using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// What one condition of a rule's page is made of: the page, its clause, the property, the comparison, its values, whether it
/// is a list, and whether it is a range.
/// </summary>
internal sealed class ConditionParts
{
    public RulePageViewModel Page { get; init; }

    public ClauseKind Clause { get; init; }

    public string PropertyName { get; init; }

    public Comparison Comparison { get; init; }

    public IReadOnlyList<string> Values { get; init; }

    public bool IsList { get; init; }

    public bool IsRange { get; init; }
}