namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The words for the errors of a build that fails.
/// </summary>
internal static class BuildFailureText
{
    /// <summary>
    /// The errors counted in plain English, leaving out a half that is zero: "1 compile error",
    /// "1 compile error and 2 errors of rules set to error".
    /// </summary>
    /// <param name="compileErrors">How many errors the compiler gave.</param>
    /// <param name="ruleErrors">How many findings of rules set to error stopped the build.</param>
    /// <returns>The counts as a phrase.</returns>
    public static string Count(int compileErrors, int ruleErrors)
    {
        if(ruleErrors == 0)
            return CompileErrors(compileErrors);

        if(compileErrors == 0)
            return RuleErrors(ruleErrors);

        return CompileErrors(compileErrors) + " and " + RuleErrors(ruleErrors);
    }

    private static string CompileErrors(int count)
    {
        return count == 1 ? "1 compile error" : $"{count} compile errors";
    }

    private static string RuleErrors(int count)
    {
        return count == 1 ? "1 error of a rule set to error" : $"{count} errors of rules set to error";
    }
}