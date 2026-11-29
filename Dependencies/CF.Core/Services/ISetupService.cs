using CF.Core.Setup;

namespace CF.Core.Services;

/// <summary>
/// Gets the program and a repository ready for the hook.
/// </summary>
public interface ISetupService
{
    /// <summary>
    /// Writes the full path of the program into the user's git settings and adds its folder to the user's PATH, or only
    /// says so when the options ask for a dry run.
    /// </summary>
    /// <param name="programPath">The absolute path to the current executable.</param>
    /// <param name="options">Whether to update PATH or only print the steps.</param>
    /// <returns>The setup actions and any failure.</returns>
    SetupReport Install(string programPath, InstallOptions options);

    /// <summary>
    /// Writes starter settings and sets up the selected hook or reports the changes in print mode.
    /// </summary>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <param name="hook">The hook to configure.</param>
    /// <param name="print">Whether to report the changes without writing them.</param>
    /// <returns>The settings and hook setup result.</returns>
    SetupReport Init(string folder, HookKind hook = HookKind.PrePush, bool print = false);

    /// <summary>Whether the repository's root settings file exists.</summary>
    /// <param name="path">The path to the settings file.</param>
    /// <returns>True when the settings file exists.</returns>
    bool HasSettings(string path);

    /// <summary>Writes only the starter settings, leaving an existing file as it is.</summary>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <returns>The result of attempting to create the settings file.</returns>
    SetupReport StartSettings(string folder);

    /// <summary>Adds the line Doctor previewed, provided the same insertion is still safe.</summary>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <param name="addition">The hook line addition previewed in Doctor.</param>
    /// <returns>The result of attempting the insertion.</returns>
    SetupReport AddHookLine(string folder, HookAddition addition);
}