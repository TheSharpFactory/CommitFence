using CF.Core.Code;

namespace CF.Core.Review;

/// <summary>
/// The one reason given to every rule that needs the build when a part of the build fails.
/// </summary>
internal static class FailedBuildReason
{
    /// <summary>
    /// Why the rules that need the build were not run, and what to do first.
    /// </summary>
    /// <param name="answers">What the build answered; may be null.</param>
    /// <returns>The sentence naming each failed build, or null when no build of the answers fails.</returns>
    public static string Describe(MeaningAnswers answers)
    {
        if(answers == null || answers.FailedBuilds.Count == 0)
            return null;

        return "the build fails, so nothing is known about what the code refers to. Fix the build first: " + string.Join("; ", answers.FailedBuilds);
    }
}