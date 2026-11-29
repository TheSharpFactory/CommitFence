using System;
using System.Collections.Generic;
using CF.App.Rules.Page;
using Xunit;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The entries of a picker on a rule's page, found by their key.
/// </summary>
internal static class PickerEntries
{
    /// <summary>
    /// The one entry of the picker with the key; the test fails when there is none or more than one.
    /// </summary>
    public static PickerEntryViewModel OnlyWithKey(IEnumerable<PickerItemViewModel> items, string key)
    {
        var matches = new List<PickerEntryViewModel>();

        foreach(var item in items)
        {
            if(item is PickerEntryViewModel entry && string.CompareOrdinal(entry.Key, key) == 0)
                matches.Add(entry);
        }

        return Assert.Single(matches);
    }

    /// <summary>
    /// The first entry of the picker with the key, as a person finds it from the top.
    /// </summary>
    public static PickerEntryViewModel FirstWithKey(IEnumerable<PickerItemViewModel> items, string key)
    {
        foreach(var item in items)
        {
            if(item is PickerEntryViewModel entry && string.CompareOrdinal(entry.Key, key) == 0)
                return entry;
        }

        throw new InvalidOperationException("The picker has no entry " + key + ".");
    }
}