using System;
using System.Collections.Generic;
using CF.Core.Texts;

namespace CF.Tests.Analysis.Support;

/// <summary>
/// Reads the places of one use out of fact lines.
/// </summary>
internal static class FactPlaces
{
    // The places of one thing used, as the fact writes them (line:column, comma between), over every member that uses it.
    public static string PlacesOfUse(IReadOnlyList<string> facts, string used)
    {
        var places = new List<string>();

        foreach(var fact in facts)
        {
            var fields = TextPieces.PiecesOf(fact.AsSpan(), '|');

            if(string.CompareOrdinal(fields[0], "U") == 0 && string.CompareOrdinal(fields[4], used) == 0)
                places.Add(fields[9]);
        }

        return string.Join(",", places);
    }
}