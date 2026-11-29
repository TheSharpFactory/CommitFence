namespace CF.Core.Setup;

/// <summary>
/// Judges the lowest version a repository accepts (the requires key of commitfence.json)
/// against the version of the running program.
/// </summary>
public static class VersionRequirement
{
    /// <summary>
    /// Whether the text can be written as the requires value: one to four whole numbers separated by dots.
    /// </summary>
    /// <param name="requires">The text to check.</param>
    /// <returns>True when the text is a version.</returns>
    public static bool IsValid(string requires)
    {
        return ProductVersion.TryParse(requires) != null;
    }

    /// <summary>
    /// The plain message to show when the running program is older than the repository requires, or nothing when it is
    /// not older.
    /// </summary>
    /// <remarks>
    /// A program whose own version cannot be read is taken as older, since nothing can be shown about it.
    /// </remarks>
    /// <param name="requires">The lowest version the repository accepts, or nothing when it names none.</param>
    /// <param name="currentVersion">The version of the running program.</param>
    /// <returns>The message to show, or nothing when the program is not older.</returns>
    public static string Refusal(string requires, string currentVersion)
    {
        if(requires == null)
            return null;

        var lowest = ProductVersion.TryParse(requires);

        if(lowest == null)
            return $"this repository requires a version that cannot be read: '{requires}'";

        var current = ProductVersion.TryParseOwn(currentVersion);

        if(current != null && current.CompareTo(lowest) >= 0)
            return null;

        return $"this repository requires CommitFence {lowest} or newer, and this program is {currentVersion}: update CommitFence, then try again";
    }
}