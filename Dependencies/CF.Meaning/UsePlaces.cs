using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Meaning;

/// <summary>
/// The places where one target is used and what is known of each place, in file order.
/// </summary>
/// <remarks>
/// Every place keeps its own details: two calls to the same constructor in one member, one with a comparer and one
/// without, are two places and never overwrite each other.
/// </remarks>
internal sealed class UsePlaces
{
    private readonly SortedDictionary<int, UsePlace> _places = new SortedDictionary<int, UsePlace>();

    /// <summary>Records a use, joining what syntax and operations find at the same place.</summary>
    public void Add(int position, UsePlace place)
    {
        if(_places.TryGetValue(position, out var known))
            place = known.Join(place);

        _places[position] = place;
    }

    /// <summary>
    /// Writes the positions as line and column pairs, then the names, the call marks, the type arguments and the passed
    /// parameter types as parallel lists. A list leaves out its empty entries at the end.
    /// </summary>
    public string ToText(SyntaxTree tree, CancellationToken cancellation)
    {
        var positions = new StringBuilder();
        var names = new List<string>();
        var calls = new List<string>();
        var typeArguments = new List<string>();
        var passed = new List<string>();
        foreach(var place in _places)
        {
            if(positions.Length > 0)
                positions.Append(',');

            var start = tree.GetLineSpan(new TextSpan(place.Key, 0), cancellation).StartLinePosition;
            positions.Append((start.Line + 1).ToString(CultureInfo.InvariantCulture));
            positions.Append(':');
            positions.Append((start.Character + 1).ToString(CultureInfo.InvariantCulture));

            names.Add(place.Value.WrittenName);
            calls.Add(place.Value.IsCall ? "1" : string.Empty);
            typeArguments.Add(place.Value.TypeArguments);
            passed.Add(place.Value.PassedParameterTypes);
        }

        return FactText.Join(positions.ToString(), JoinList(names, ","), JoinList(calls, ","), JoinList(typeArguments, ";"), JoinList(passed, ";"));
    }

    private static string JoinList(List<string> entries, string separator)
    {
        var last = entries.Count;
        while(last > 0 && entries[last - 1].Length == 0)
            last--;

        return string.Join(separator, entries.Take(last));
    }
}