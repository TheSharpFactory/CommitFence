using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// One condition as the page holds it: a property, a comparison and its values. A range, "at least" with "at most" on one property,
/// is one of these with both bounds as its two values.
/// </summary>
internal sealed record ConditionShape(string PropertyName, Comparison Comparison, bool IsList, IReadOnlyList<string> Values, bool IsRange);