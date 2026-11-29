using System.Collections.Generic;

namespace CF.Core.Structure;

/// <summary>
/// Which module may use which. With an allow list, a direction that is not listed is a breach;
/// a forbid list names the breaches instead. A module may always use itself.
/// </summary>
public sealed class LayerDirections
{
    /// <summary>
    /// Creates the directions.
    /// </summary>
    /// <param name="allow">The directions the allow list names.</param>
    /// <param name="forbid">The directions the forbid list names.</param>
    /// <param name="hasAllowList">Whether the settings have an allow list; null to decide by whether it names any direction.</param>
    /// <param name="hasForbidList">Whether the settings have a forbid list; null to decide by whether it names any direction.</param>
    public LayerDirections(IReadOnlyList<ModulePair> allow, IReadOnlyList<ModulePair> forbid, bool? hasAllowList = null, bool? hasForbidList = null)
    {
        Allow = allow;
        Forbid = forbid;
        HasAllowList = hasAllowList.HasValue ? hasAllowList.Value : allow.Count > 0;
        HasForbidList = hasForbidList.HasValue ? hasForbidList.Value : forbid.Count > 0;
    }

    /// <summary>
    /// The directions that are allowed by the allow list.
    /// </summary>
    public IReadOnlyList<ModulePair> Allow { get; }

    /// <summary>
    /// The directions that are never allowed.
    /// </summary>
    public IReadOnlyList<ModulePair> Forbid { get; }

    /// <summary>Whether the file has an allow list, even if it lists no pairs.</summary>
    public bool HasAllowList { get; }

    /// <summary>Whether the file has a forbid list, even if it lists no pairs.</summary>
    public bool HasForbidList { get; }

    /// <summary>The optional cycle rule, preserved in settings until it can be judged.</summary>
    public bool? NoCycles { get; init; }

    /// <summary>
    /// Whether the directions say anything at all.
    /// </summary>
    public bool IsEmpty
    {
        get { return !HasAllowList && !HasForbidList; }
    }

    /// <summary>
    /// Whether code of the first module may use code of the second.
    /// </summary>
    /// <param name="from">The module whose code uses.</param>
    /// <param name="to">The module whose code is used.</param>
    /// <returns>True when the use is permitted.</returns>
    public bool Permits(string from, string to)
    {
        if(from == to)
            return true;

        if(Lists(Forbid, from, to))
            return false;

        var needsPermission = HasAllowList && (!HasForbidList || Allow.Count > 0);

        return !needsPermission || Lists(Allow, from, to);
    }

    private static bool Lists(IReadOnlyList<ModulePair> pairs, string from, string to)
    {
        foreach(var pair in pairs)
        {
            if(pair.Is(from, to))
                return true;
        }

        return false;
    }
}