namespace CF.Core.Rules.Settings;

/// <summary>
/// The settings text as one read found it, with the revision that names exactly those bytes.
/// </summary>
internal sealed class SettingsVersion
{
    public SettingsVersion(string text, string revision)
    {
        Text = text;
        Revision = revision;
    }

    public string Text { get; }

    public string Revision { get; }
}