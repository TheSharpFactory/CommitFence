using CF.Core.Setup;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// The start of settings that ignores the folder and answers the one report it holds.
/// </summary>
internal sealed class FixedSetupStart
{
    private readonly SetupReport _report;

    public FixedSetupStart(SetupReport report)
    {
        _report = report;
    }

    /// <summary>
    /// Answers the start of settings in a folder.
    /// </summary>
    /// <param name="folder">The folder the settings are started in.</param>
    /// <returns>The one report this holds.</returns>
    public SetupReport Report(string folder)
    {
        return _report;
    }
}