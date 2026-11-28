using System.Runtime.CompilerServices;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>Keeps what is known of a particular usage occurrence for as long as its source point is held.</summary>
internal static class UseDetails
{
    private static readonly ConditionalWeakTable<SourcePoint, UseDetail> _details = new ConditionalWeakTable<SourcePoint, UseDetail>();

    /// <summary>Associates the detail of a call with the occurrence parsed from a usage fact.</summary>
    public static void Add(SourcePoint place, UseDetail detail)
    {
        _details.Add(place, detail);
    }

    /// <summary>Whether the occurrence is a call.</summary>
    public static bool IsCall(SourcePoint place)
    {
        return _details.TryGetValue(place, out var detail) && detail.IsCall;
    }

    /// <summary>What is known of the occurrence: a reference to a type or a member when no call was found there.</summary>
    public static UseDetail Find(SourcePoint place)
    {
        return _details.TryGetValue(place, out var detail) ? detail : UseDetail.Reference;
    }
}