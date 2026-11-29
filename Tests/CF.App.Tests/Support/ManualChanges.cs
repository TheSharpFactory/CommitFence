using System;
using CF.App.Rules;

namespace CF.App.Tests.Support;

/// <summary>
/// A settings file (or .editorconfig) that changes when the test says so, in place of the watcher of the disk.
/// </summary>
internal sealed class ManualChanges : ISettingsChangeSource
{
    public event Action Changed;

    public void Raise()
    {
        var handler = Changed;

        if(handler != null)
            handler();
    }

    public void Dispose()
    {
    }
}