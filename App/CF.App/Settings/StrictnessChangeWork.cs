using CF.Core.Services;

namespace CF.App.Settings;

/// <summary>
/// Applies one strictness write through the settings service on a background thread.
/// </summary>
internal sealed class StrictnessChangeWork
{
    private readonly ISettingsService _settings;
    private readonly string _folderPath;
    private readonly IStrictnessWrite _write;

    public StrictnessChangeWork(ISettingsService settings, string folderPath, IStrictnessWrite write)
    {
        _settings = settings;
        _folderPath = folderPath;
        _write = write;
    }

    public StrictnessChange Run()
    {
        return _settings.ChangeStrictness(_folderPath, _write.Apply, _write.UndoRevision);
    }
}