namespace CF.Analysis.Build;

/// <summary>
/// The logic of answers that may be undecided: an undecided part decides the whole only when the other parts do not.
/// </summary>
internal static class ConditionAnswers
{
    /// <summary>Both hold: false when either is false, true when both are true, undecided otherwise.</summary>
    /// <param name="left">The first answer.</param>
    /// <param name="right">The second answer.</param>
    /// <returns>The answer of both.</returns>
    public static ConditionAnswer Both(ConditionAnswer left, ConditionAnswer right)
    {
        if(left == ConditionAnswer.False || right == ConditionAnswer.False)
            return ConditionAnswer.False;

        if(left == ConditionAnswer.True && right == ConditionAnswer.True)
            return ConditionAnswer.True;

        return ConditionAnswer.Undecided;
    }

    /// <summary>Either holds: true when either is true, false when both are false, undecided otherwise.</summary>
    /// <param name="left">The first answer.</param>
    /// <param name="right">The second answer.</param>
    /// <returns>The answer of either.</returns>
    public static ConditionAnswer Either(ConditionAnswer left, ConditionAnswer right)
    {
        if(left == ConditionAnswer.True || right == ConditionAnswer.True)
            return ConditionAnswer.True;

        if(left == ConditionAnswer.False && right == ConditionAnswer.False)
            return ConditionAnswer.False;

        return ConditionAnswer.Undecided;
    }

    /// <summary>The opposite: undecided stays undecided.</summary>
    /// <param name="answer">The answer.</param>
    /// <returns>The opposite answer.</returns>
    public static ConditionAnswer Not(ConditionAnswer answer)
    {
        if(answer == ConditionAnswer.True)
            return ConditionAnswer.False;

        if(answer == ConditionAnswer.False)
            return ConditionAnswer.True;

        return ConditionAnswer.Undecided;
    }
}