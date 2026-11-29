using System.IO;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Writes a newer settings file while a settings store is working: once, at the first read of the replacement the store
/// wrote, as another program that saves in between does.
/// </summary>
internal sealed class NewerSettingsEdit
{
    private readonly string _newer;
    private bool _written;

    public NewerSettingsEdit(string newer)
    {
        _newer = newer;
    }

    public void AfterRead(string path, string text)
    {
        if(_written || !SettingsReplacement.IsReadOf(path))
            return;

        _written = true;
        File.WriteAllText(SettingsReplacement.SettingsPathBeside(path), _newer);
    }
}