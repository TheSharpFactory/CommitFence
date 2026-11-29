using System;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.App.Settings;

/// <summary>
/// Changes what one severity word of .editorconfig does. Only "Your own" has words to change: the write is refused when
/// another preset was chosen in the meantime.
/// </summary>
internal sealed class EffectStrictnessWrite : IStrictnessWrite
{
    private readonly Severity? _effect;

    public EffectStrictnessWrite(string word, Severity? effect)
    {
        Word = word;
        _effect = effect;
    }

    public string Word { get; }

    public string UndoRevision
    {
        get { return null; }
    }

    public Strictness Apply(Strictness current)
    {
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