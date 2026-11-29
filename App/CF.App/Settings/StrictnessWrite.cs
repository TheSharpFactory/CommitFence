using System;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.App.Settings;

/// <summary>
/// One queued strictness update: choosing a preset, changing one severity word, or restoring a previous strictness.
/// </summary>
internal sealed class StrictnessWrite
{
    private readonly StrictnessPreset? _preset;
    private readonly Severity? _effect;
    private readonly Strictness _restored;

    private StrictnessWrite(StrictnessPreset? preset, string word, Severity? effect, Strictness restored)
    {
        _preset = preset;
        Word = word;
        _effect = effect;
        _restored = restored;
    }

    public string Word { get; }

    public string UndoRevision { get; private init; }

    public static StrictnessWrite ForPreset(StrictnessPreset preset)
    {
        return new StrictnessWrite(preset, null, null, null);
    }

    public static StrictnessWrite ForEffect(string word, Severity? effect)
    {
        return new StrictnessWrite(null, word, effect, null);
    }

    public static StrictnessWrite ForUndo(Strictness before, string revision)
    {
        return new StrictnessWrite(null, null, null, before)
        {
            UndoRevision = revision
        };
    }

    public Strictness Apply(Strictness current)
    {
        if(_restored != null)
            return _restored;

        if(_preset.HasValue)
        {
            return _preset.Value == StrictnessPreset.Custom
                ? current with { Preset = StrictnessPreset.Custom }
                : Strictness.For(_preset.Value);
        }

        if(current.Preset != StrictnessPreset.Custom)
            throw new RuleChangeException("Could not write commitfence.json: Your own is no longer chosen.");

        if(string.CompareOrdinal(Word, "error") == 0)
            return current with { Error = _effect };

        if(string.CompareOrdinal(Word, "warning") == 0)
            return current with { Warning = _effect };

        if(string.CompareOrdinal(Word, "suggestion") == 0)
            return current with { Suggestion = _effect };

        throw new ArgumentOutOfRangeException(nameof(Word));
    }
}