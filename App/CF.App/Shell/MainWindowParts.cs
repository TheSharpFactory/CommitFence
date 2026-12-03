using System;
using CF.App.Rules;
using CF.Composition;

namespace CF.App.Shell;

/// <summary>
/// What the window is made of: the services, the folder the program works on, the folder it is installed in, what it does with an
/// error nobody expected, and how it hears that a file of the folder changed on disk.
/// </summary>
internal sealed class MainWindowParts
{
    /// <summary>The services of the product.</summary>
    public CommitFenceServices Services { get; init; }

    /// <summary>The folder the program works on.</summary>
    public string Folder { get; init; }

    /// <summary>The folder the program is installed in.</summary>
    public string InstallFolder { get; init; }

    /// <summary>Writes an error nobody expected to the crash log and gives back the words for the person.</summary>
    public ErrorReport Errors { get; init; }

    /// <summary>
    /// Makes what says when the file at the given path changes, so the screens read the settings file and .editorconfig again
    /// after a change made outside the app.
    /// </summary>
    public Func<string, ISettingsChangeSource> WatchFile { get; init; }
}