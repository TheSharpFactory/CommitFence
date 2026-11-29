using CF.App.Settings;

namespace CF.App.Tests.Support.Settings;

/// <summary>
/// What a test of the Settings screen waits for from its languages.
/// </summary>
internal sealed class SettingsLanguageWait
{
    private readonly SettingsViewModel _settings;

    public SettingsLanguageWait(SettingsViewModel settings)
    {
        _settings = settings;
    }

    public bool HasLanguageCards()
    {
        return _settings.LanguageCards.Count > 0;
    }
}