using System;
using System.IO;
using System.Threading;
using Avalonia.Threading;

namespace CF.App.Rules;

/// <summary>
/// Says when the settings file changes on disk, so that a change made by the command line shows in the list without a
/// restart. It only watches: nothing here reads or writes the file.
/// </summary>
internal sealed class SettingsFileWatcher : ISettingsChangeSource
{
    private static readonly TimeSpan _quietTime = TimeSpan.FromMilliseconds(150);

    private readonly FileSystemWatcher _watcher;
    private readonly Timer _timer;

    public SettingsFileWatcher(string settingsPath)
    {
        _timer = new Timer(OnQuietTimeOver, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        var folder = Path.GetDirectoryName(settingsPath);

        if(folder == null || !Directory.Exists(folder))
            return;

        _watcher = new FileSystemWatcher(folder, Path.GetFileName(settingsPath))
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime
        };
        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Deleted += OnFileEvent;
        _watcher.Renamed += OnFileEvent;
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>
    /// Raised on the interface's thread, shortly after the file stopped changing.
    /// </summary>
    public event Action Changed;

    public void Dispose()
    {
        if(_watcher != null)
            _watcher.Dispose();

        _timer.Dispose();
    }

    private void OnQuietTimeOver(object state)
    {
        Dispatcher.UIThread.Post(RaiseChanged);
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        Restart();
    }

    private void Restart()
    {
        _timer.Change(_quietTime, Timeout.InfiniteTimeSpan);
    }

    private void RaiseChanged()
    {
        if(Changed != null)
            Changed();
    }
}