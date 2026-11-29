using System.IO;
using System.Text;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Saves the settings file again with a byte order mark while a settings store is working, at each read of the replacement
/// the store wrote, and keeps the bytes it left.
/// </summary>
internal sealed class ByteOrderMarkEdit
{
    public byte[] LastWrittenBytes { get; private set; }

    public void AfterRead(string path, string text)
    {
        if(!SettingsReplacement.IsReadOf(path))
            return;

        var settingsPath = SettingsReplacement.SettingsPathBeside(path);

        File.WriteAllText(settingsPath, File.ReadAllText(settingsPath), Encoding.UTF8);
        LastWrittenBytes = File.ReadAllBytes(settingsPath);
    }
}