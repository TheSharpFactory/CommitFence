using CF.Core.Rules;

namespace CF.App.Settings;

/// <summary>
/// Chooses a preset. "Your own" keeps the three effects the file holds; any other preset brings its own.
/// </summary>
internal sealed class PresetStrictnessWrite : IStrictnessWrite
{
    private readonly StrictnessPreset _preset;

    public PresetStrictnessWrite(StrictnessPreset preset)
    {
        _preset = preset;
    }

    public string Word
    {
        get { return null; }
    }

    public string UndoRevision
    {
        get { return null; }
    }

    public Strictness Apply(Strictness current)
    {
        if(_preset == StrictnessPreset.Custom)
            return current with { Preset = StrictnessPreset.Custom };

        return Strictness.For(_preset);
    }
}