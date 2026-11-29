using System.Collections.Generic;

namespace CF.App.Architecture;

/// <summary>Compares two modules by their position in the ordered layers.</summary>
internal sealed class ModuleRank
{
    private readonly IReadOnlyDictionary<string, int> _rank;

    public ModuleRank(IReadOnlyDictionary<string, int> rank)
    {
        _rank = rank;
    }

    public int Compare(string left, string right)
    {
        return _rank.GetValueOrDefault(left).CompareTo(_rank.GetValueOrDefault(right));
    }
}