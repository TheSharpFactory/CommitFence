namespace CF.Analysis.Build;

/// <summary>
/// What a condition of a build file says, as far as it can be told without building.
/// </summary>
internal enum ConditionAnswer
{
    /// <summary>The condition does not hold.</summary>
    False,

    /// <summary>The condition holds.</summary>
    True,

    /// <summary>Whether the condition holds cannot be told without building.</summary>
    Undecided
}