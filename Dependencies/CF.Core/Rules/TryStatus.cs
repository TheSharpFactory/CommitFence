namespace CF.Core.Rules;

/// <summary>
/// Whether a rule could be tried on some code.
/// </summary>
public enum TryStatus
{
    /// <summary>
    /// The rule was run on the code; the verdicts hold the outcomes, none when the code has no artifact of the rule's
    /// type.
    /// </summary>
    Tried,

    /// <summary>
    /// The rule judges what sample code alone does not tell (the compiler's warnings, a project or a solution file, whether a
    /// const field is needed as a constant, what only an evaluated project knows), or the analysis cannot run on this
    /// machine, so it cannot be tried on the code.
    /// </summary>
    CannotBeTried,

    /// <summary>
    /// The code does not parse, so nothing can be said about its artifacts.
    /// </summary>
    DoesNotParse,

    /// <summary>
    /// The rule reads the file's name, which is missing from the sample.
    /// </summary>
    NeedsFileName
}