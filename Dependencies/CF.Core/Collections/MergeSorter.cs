using System;
using System.Collections.Generic;

namespace CF.Core.Collections;

/// <summary>
/// Sorts one list by merging sorted halves. A merge takes the left item first when two items compare equal, so the
/// items keep the order they had.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal sealed class MergeSorter<T>
{
    private readonly List<T> _items;
    private readonly Comparison<T> _comparison;
    private readonly T[] _merged;

    public MergeSorter(List<T> items, Comparison<T> comparison)
    {
        _items = items;
        _comparison = comparison;
        _merged = new T[items.Count];
    }

    public void Sort()
    {
        SortRange(0, _items.Count);
    }

    private void SortRange(int start, int end)
    {
        if(end - start < 2)
            return;

        var middle = start + ((end - start) / 2);

        SortRange(start, middle);
        SortRange(middle, end);
        Merge(start, middle, end);
    }

    private void Merge(int start, int middle, int end)
    {
        var left = start;
        var right = middle;
        var count = 0;

        while(left < middle && right < end)
        {
            if(_comparison(_items[left], _items[right]) <= 0)
            {
                _merged[count] = _items[left];
                left++;
            }
            else
            {
                _merged[count] = _items[right];
                right++;
            }

            count++;
        }

        for(var i = left; i < middle; i++)
        {
            _merged[count] = _items[i];
            count++;
        }

        for(var i = right; i < end; i++)
        {
            _merged[count] = _items[i];
            count++;
        }

        for(var i = 0; i < count; i++)
        {
            _items[start + i] = _merged[i];
        }
    }
}