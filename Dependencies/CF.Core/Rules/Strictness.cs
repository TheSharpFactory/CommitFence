using System;
using CF.Core.Findings;

namespace CF.Core.Rules;

/// <summary>The effect of the three configurable severity words. A null effect means off.</summary>
public sealed record Strictness
{
    private static string QuietName { get; } = "quiet";
    private static string StandardName { get; } = "standard";
    private static string StrictName { get; } = "strict";

    /// <summary>Creates a mapping of source severity words to push effects.</summary>
    /// <param name="preset">The preset that describes the mapping.</param>
    /// <param name="error">The effect of an error, or null to turn it off.</param>
    /// <param name="warning">The effect of a warning, or null to turn it off.</param>
    /// <param name="suggestion">The effect of a suggestion, or null to turn it off.</param>
    public Strictness(StrictnessPreset preset, Severity? error, Severity? warning, Severity? suggestion)
    {
        Preset = preset;
        Error = error;
        Warning = warning;
        Suggestion = suggestion;
    }

    /// <summary>The preset that describes the mapping.</summary>
    public StrictnessPreset Preset { get; init; }

    /// <summary>The effect of an error, or null when off.</summary>
    public Severity? Error { get; init; }

    /// <summary>The effect of a warning, or null when off.</summary>
    public Severity? Warning { get; init; }

    /// <summary>The effect of a suggestion, or null when off.</summary>
    public Severity? Suggestion { get; init; }
    /// <summary>The mapping used when the settings file leaves strictness out.</summary>
    public static Strictness Standard { get; } = new Strictness(StrictnessPreset.Standard, Severity.Block, Severity.Warn, Severity.Warn);

    /// <summary>Builds a named mapping.</summary>
    /// <param name="preset">The named preset to build.</param>
    /// <returns>The effects of the preset.</returns>
    public static Strictness For(StrictnessPreset preset)
    {
        switch(preset)
        {
            case StrictnessPreset.Quiet:
                return new Strictness(preset, Severity.Block, Severity.Warn, null);
            case StrictnessPreset.Standard:
                return Standard;
            case StrictnessPreset.Strict:
                return new Strictness(preset, Severity.Block, Severity.Block, Severity.Warn);
            default:
                throw new ArgumentOutOfRangeException(nameof(preset));
        }
    }

    /// <summary>Reads the name of a selectable preset as written in settings and command arguments.</summary>
    /// <param name="name">The preset name as written.</param>
    /// <returns>The named preset, or null for an unknown name.</returns>
    public static StrictnessPreset? ReadPreset(string name)
    {
        if(string.CompareOrdinal(name, QuietName) == 0)
            return StrictnessPreset.Quiet;

        if(string.CompareOrdinal(name, StandardName) == 0)
            return StrictnessPreset.Standard;

        if(string.CompareOrdinal(name, StrictName) == 0)
            return StrictnessPreset.Strict;

        return null;
    }

    /// <summary>Gets the push effect of a word the file uses.</summary>
    /// <param name="word">The severity word from the tool's settings file.</param>
    /// <returns>The push effect, or null when the word is unknown or turned off.</returns>
    public Severity? EffectOf(string word)
    {
        // Tool settings can use different casing for severity words.
        var severity = word.ToLowerInvariant();

        if(string.CompareOrdinal(severity, "error") == 0)
            return Error;

        if(string.CompareOrdinal(severity, "warning") == 0)
            return Warning;

        if(string.CompareOrdinal(severity, "suggestion") == 0)
            return Suggestion;

        return null;
    }
}