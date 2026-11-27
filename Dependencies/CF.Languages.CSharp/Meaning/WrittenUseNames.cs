using System.Runtime.CompilerServices;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>Keeps C# spelling with a particular usage occurrence for as long as its source point is held.</summary>
internal static class WrittenUseNames
{
    private static readonly ConditionalWeakTable<SourcePoint, string> _names = new ConditionalWeakTable<SourcePoint, string>();

    /// <summary>Associates a written name with the occurrence parsed from a usage fact.</summary>
    public static void Add(SourcePoint place, string name)
    {
        _names.Add(place, name);
    }

    /// <summary>Whether a simple name was written for this occurrence.</summary>
    public static bool Has(SourcePoint place)
    {
        return _names.TryGetValue(place, out _);
    }

    /// <summary>The written name of the occurrence, or empty when the compiler supplied it.</summary>
    public static string Find(SourcePoint place)
    {
        return _names.TryGetValue(place, out var name) ? name : string.Empty;
    }
}