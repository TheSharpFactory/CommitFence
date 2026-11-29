using System;
using System.Collections.Generic;

namespace CF.Core.Collections;

/// <summary>
/// Sorts a list in place and keeps the order of the items that compare equal, as OrderBy does and List.Sort does not.
/// </summary>
public static class StableSort
{
    /// <summary>
    /// Puts the items in the order the comparison gives. Two items that compare equal stay in the order they had.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="items">The list to sort; it is changed in place.</param>
    /// <param name="comparison">Below zero when the first item comes first, zero when the two are equal, above zero when the second comes first.</param>
    public static void Sort<T>(List<T> items, Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(comparison);

        if(items.Count < 2)
            return;

        var sorter = new MergeSorter<T>(items, comparison);

        sorter.Sort();
    }
}