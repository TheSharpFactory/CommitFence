using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CF.Core.Ports;

namespace CF.App.Architecture;

/// <summary>The sentence under "Every direction": how many directions there are, how the list reads and what breaks one.</summary>
internal static class ListFoot
{
    public static string Text(ModuleLayers layers, int directionCount, IReadOnlyList<StructureBreach> breaches)
    {
        var rule = layers.Cycles.Count == 0
            ? "; a module may use only modules in the layers after its own."
            : ". " + Cycles(layers.Cycles);

        return $"Every direction: {directionCount}. Each row is a module and the modules it may use. Layer 1 is the top" +
            rule + Breaks(layers, breaches);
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

    private static string Breaks(ModuleLayers layers, IReadOnlyList<StructureBreach> breaches)
    {
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);

        for(var i = 0; i < layers.Rows.Count; i++)
        {
            foreach(var module in layers.Rows[i])
            {
                rows.Add(module, i + 1);
            }
        }

        var seen = new HashSet<ModulePair>();
        var sentences = new StringBuilder();

        foreach(var breach in breaches)
        {
            if(!seen.Add(new ModulePair(breach.FromModule, breach.ToModule)))
                continue;

            if(seen.Count > 3)
                continue;

            var from = rows.GetValueOrDefault(breach.FromModule);
            var to = rows.GetValueOrDefault(breach.ToModule);

            sentences.Append($" {breach.FromModule}, in layer {from}, uses {breach.ToModule}, in layer {to}: that use breaks a direction.");
        }

        if(seen.Count > 3)
            sentences.Append($" And {seen.Count - 3} more.");

        return sentences.ToString();
    }
}