using System;
using System.Collections.Generic;
using System.Linq;

namespace CF.App.Architecture;

/// <summary>The sentence under "Every direction": how many directions there are and how the list reads.</summary>
internal static class ListFoot
{
    public static string Text(ModuleLayers layers, int directionCount)
    {
        var rule = layers.Cycles.Count == 0
            ? "; a module may use only modules in the layers after its own."
            : ". " + Cycles(layers.Cycles);

        return $"Every direction: {directionCount}. Each row is a module and the modules it may use. Layer 1 is the top" + rule;
    }

    // Modules that may use each other cannot stand one above the other: they share a layer, and the foot says which.
    private static string Cycles(IReadOnlyList<IReadOnlyList<string>> cycles)
    {
        var named = new List<string>();

        for(var i = 0; i < Math.Min(3, cycles.Count); i++)
        {
            var cycle = cycles[i];
            var last = cycle.Count - 1;

            named.Add(string.Join(", ", cycle.Take(last)) + " and " + cycle[last] + " may use each other: they share a layer.");
        }

        if(cycles.Count > 3)
            named.Add($"And {cycles.Count - 3} more groups do the same.");

        return string.Join(" ", named);
    }
}