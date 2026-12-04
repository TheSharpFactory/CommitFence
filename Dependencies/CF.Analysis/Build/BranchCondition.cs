namespace CF.Analysis.Build;

/// <summary>
/// What the condition of one When of a Choose said in the pass of the properties, kept for the pass of the items.
/// </summary>
internal sealed class BranchCondition
{
    public BranchCondition(ConditionAnswer answer, string unknownProperty)
    {
        Answer = answer;
        UnknownProperty = unknownProperty;
    }

    /// <summary>What the condition said.</summary>
    public ConditionAnswer Answer { get; }

    /// <summary>The property that left it undecided; null when it was decided or no property is to blame.</summary>
    public string UnknownProperty { get; }
}