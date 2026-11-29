namespace CF.App.Shell;

/// <summary>
/// What the program does with an error nobody expected, for the screens that catch one. The program sets it once, before the
/// screens are built, because a screen may fail while it is being built; until then, and in a test that sets nothing, an error is
/// only described to the person and written nowhere.
/// </summary>
internal static class UnexpectedErrors
{
    /// <summary>
    /// The report in force.
    /// </summary>
    public static ErrorReport Report { get; set; } = new ErrorReport(null);
}