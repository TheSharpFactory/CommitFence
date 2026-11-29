using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>The strictness in effect, choices to display, and the Rules list's counts by effect.</summary>
public sealed class StrictnessReport
{
    /// <summary>The strictness in effect. Always set: the sentence of the counts names its preset.</summary>
    public Strictness Current { get; init; }

    /// <summary>The presets shown as the columns of the table, in order.</summary>
    public IReadOnlyList<StrictnessPreset> Columns { get; init; }

    /// <summary>The rows of the table, one for each word a file can set.</summary>
    public IReadOnlyList<StrictnessRow> Rows { get; init; }

    /// <summary>How many rules of the file block a push.</summary>
    public int Blocking { get; init; }

    /// <summary>How many rules of the file only warn.</summary>
    public int Warning { get; init; }

    /// <summary>How many rules of the file are off.</summary>
    public int Off { get; init; }

    /// <summary>The rule counts in the words shared by the settings views.</summary>
    public string CountSentence
    {
        get { return $"With {Current.Preset}, {Blocking} rules of the file block a push, {Warning} only warn and {Off} are off."; }
    }
}