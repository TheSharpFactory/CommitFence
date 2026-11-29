using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CF.App.Parts;

/// <summary>
/// Makes a list a screen shows match the entries it should hold: the entries that stay are kept, and so are their controls; the
/// others are moved, added or removed.
/// </summary>
internal static class ListSync
{
    /// <summary>Changes the shown list, in place, until it holds the desired entries in their order.</summary>
    public static void Apply<T>(ObservableCollection<T> items, List<T> desired)
        where T : class
    {
        for(var i = 0; i < desired.Count; i++)
        {
            if(i < items.Count && ReferenceEquals(items[i], desired[i]))
                continue;

            var existing = IndexOfFrom(items, desired[i], i + 1);

            if(existing > i)
            {
                items.Move(existing, i);
            }
            else
            {
                items.Insert(i, desired[i]);
            }
        }

        while(items.Count > desired.Count)
            items.RemoveAt(items.Count - 1);
    }

    private static int IndexOfFrom<T>(ObservableCollection<T> items, T item, int start)
        where T : class
    {
        for(var index = start; index < items.Count; index++)
        {
            if(ReferenceEquals(items[index], item))
                return index;
        }

        return -1;
    }
}