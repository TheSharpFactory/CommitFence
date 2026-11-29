using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Services;

/// <summary>A file severity and its push effect in each column. A null effect means off.</summary>
public sealed record StrictnessRow
{
    /// <summary>Creates a strictness row.</summary>
    /// <param name="word">The severity word used by the file.</param>
    /// <param name="effects">The effects in column order, with null representing off.</param>
    public StrictnessRow(string word, IReadOnlyList<Severity?> effects)
    {
        Word = word;
        Effects = effects;
    }

    /// <summary>The severity word used by the file.</summary>
    public string Word { get; init; }

    /// <summary>The effects in column order, with null representing off.</summary>
    public IReadOnlyList<Severity?> Effects { get; init; }
}