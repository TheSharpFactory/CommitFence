using System.Collections.Generic;
using System.IO;
using CF.App.Rules;

namespace CF.App.Tests.Support;

/// <summary>
/// The files the main window's model watches, each one changing only when the test says so, in place of the watchers of the disk:
/// no event the test did not raise reaches a screen.
/// </summary>
internal sealed class ManualFileChanges
{
    private readonly List<string> _paths = new List<string>();
    private readonly List<ManualChanges> _sources = new List<ManualChanges>();

    /// <summary>
    /// What the model is given for the file at the path: a source that changes only when <see cref="Raise"/> names the file.
    /// </summary>
    public ISettingsChangeSource Watch(string path)
    {
        var source = new ManualChanges();

        _paths.Add(path);
        _sources.Add(source);
        return source;
    }

    /// <summary>
    /// Says to every part of the model that watches the file of that name that it changed.
    /// </summary>
    public void Raise(string fileName)
    {
        for(var i = 0; i < _paths.Count; i++)
        {
            if(string.CompareOrdinal(Path.GetFileName(_paths[i]), fileName) == 0)
                _sources[i].Raise();
        }
    }
}