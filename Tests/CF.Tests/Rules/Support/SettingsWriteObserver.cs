using System;
using System.IO;
using System.Text;
using CF.Core.Rules.Settings;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Simulates concurrent edits or access failures when a settings store reads back a temporary <c>.new</c> file.
/// </summary>
internal sealed class SettingsWriteObserver
{
    private readonly bool _denyRead;
    private readonly string _overwriteContent;
    private readonly bool _addByteOrderMark;
    private readonly bool _onlyOnce;
    private bool _triggered;

    public SettingsWriteObserver(bool denyRead, string overwriteContent, bool addByteOrderMark, bool onlyOnce)
    {
        _denyRead = denyRead;
        _overwriteContent = overwriteContent;
        _addByteOrderMark = addByteOrderMark;
        _onlyOnce = onlyOnce;
    }

    public byte[] LastWrittenBytes { get; private set; }

    public static void BeforeRead(string path)
    {
    }

    public void AfterRead(string path, string content)
    {
        if(!path.EndsWith(".new", StringComparison.Ordinal))
            return;

        if(_onlyOnce && _triggered)
            return;

        _triggered = true;

        if(_denyRead)
            throw new UnauthorizedAccessException("The replacement cannot be read.");

        var settingsPath = Path.Combine(Path.GetDirectoryName(path), SettingsFileName.Default);

        if(_addByteOrderMark)
        {
            File.WriteAllText(settingsPath, File.ReadAllText(settingsPath), Encoding.UTF8);
            LastWrittenBytes = File.ReadAllBytes(settingsPath);
            return;
        }

        if(_overwriteContent != null)
            File.WriteAllText(settingsPath, _overwriteContent);
    }
}