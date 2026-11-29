using CF.App.Rules.Page;
using CF.App.Shell;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.App.Rules;

/// <summary>
/// What the Rules screen is made of: the rule service, the folder that is open, the catalog of rules, the changes of the settings
/// file and of .editorconfig, the setup, the clock, and what it does with an error nobody expected.
/// </summary>
internal sealed class RulesParts
{
    /// <summary>The service that reads and writes the rules.</summary>
    public IRuleService Rules { get; init; }

    /// <summary>The folder that is open.</summary>
    public OpenedFolder Folder { get; init; }

    /// <summary>The rules the catalogs offer.</summary>
    public RuleCatalog Catalog { get; init; }

    /// <summary>Says when the settings file changed; null when nothing watches it.</summary>
    public ISettingsChangeSource SettingsChanges { get; init; }

    /// <summary>Says when .editorconfig changed; null when nothing watches it.</summary>
    public ISettingsChangeSource EditorConfigChanges { get; init; }

    /// <summary>The service that writes a first settings file; null when there is none.</summary>
    public ISetupService Setup { get; init; }

    /// <summary>The clock that says when a rule was last written from the screen; null when there is none.</summary>
    public IClock Clock { get; init; }

    /// <summary>Writes an error nobody expected to the crash log and gives back the words for the person.</summary>
    public ErrorReport Errors { get; init; }
}