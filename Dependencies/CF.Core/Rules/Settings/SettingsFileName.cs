using System.IO;

namespace CF.Core.Rules.Settings;

/// <summary>
/// The name of the settings file, where each program looks for it, and how a problem in it is shown. Both programs
/// say the same thing.
/// </summary>
public static class SettingsFileName
{
    /// <summary>
    /// The name of the settings file at the root of a team's repository.
    /// </summary>
    public static string Default { get; } = "commitfence.json";

    /// <summary>
    /// The full path of the settings file of a folder: the file of that name in the folder itself.
    /// </summary>
    /// <param name="folder">The absolute path to the containing folder.</param>
    /// <returns>The absolute path to its settings file.</returns>
    public static string PathIn(string folder)
    {
        return Path.GetFullPath(Default, folder);
    }

    /// <summary>
    /// A problem in the settings file as one line: the path, then the line and column when the file says where.
    /// </summary>
    /// <param name="settingsPath">The path of the settings file.</param>
    /// <param name="exception">The problem reported by the settings reader.</param>
    /// <returns>The error with its file path and source location when available.</returns>
    public static string FormatError(string settingsPath, SettingsException exception)
    {
        if(!exception.Line.HasValue)
            return $"{settingsPath}: {exception.Message}";

        return $"{settingsPath}({exception.Line},{exception.Column}): {exception.Message}";
    }
}