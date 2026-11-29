using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>
/// Orders chart day indices by total reviews descending, then by later day index first.
/// </summary>
internal sealed class BusiestDayOrder
{
    private readonly IReadOnlyList<StatsDay> _days;

    public BusiestDayOrder(IReadOnlyList<StatsDay> days)
    {
        _days = days;
    }

    public int Compare(int left, int right)
    {
        var byTotal = _days[right].Total.CompareTo(_days[left].Total);

        if(byTotal != 0)
            return byTotal;

        return right.CompareTo(left);
    }
}