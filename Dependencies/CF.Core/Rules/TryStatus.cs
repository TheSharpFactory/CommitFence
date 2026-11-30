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
    /// The rule judges what only a build reports (the compiler's warnings, project files, whether a const field is needed
    /// as a constant), or what the code means could not be read, so it cannot be tried on code alone.
    /// </summary>
    NeedsBuild,

    /// <summary>
    /// The code does not parse, so nothing can be said about its artifacts.
    /// </summary>
    DoesNotParse,

    /// <summary>
    /// The rule reads the file's name, which is missing from the sample.
    /// </summary>
    NeedsFileName
}