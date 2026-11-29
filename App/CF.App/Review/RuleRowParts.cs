using System;

namespace CF.App.Review;

/// <summary>
/// What one row of the count by rule is made of: the rule, its title, its count, whether it blocks, its share of the largest
/// count, whether it has a bar, and how it is chosen.
/// </summary>
internal sealed class RuleRowParts
{
    public string RuleId { get; init; }

    public string Title { get; init; }

    public int Count { get; init; }

    public bool IsBlock { get; init; }

    public double Fraction { get; init; }

    public bool HasBar { get; init; }

    public Action<RuleRowViewModel> Choose { get; init; }
}