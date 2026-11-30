using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Facts;

/// <summary>
/// The places where one target is used and what is known of each place, in file order.
/// </summary>
/// <remarks>
/// Every place keeps its own details: two calls to the same constructor in one member, one with a comparer and one
/// without, are two places and never overwrite each other. The places of a tuple type are the exception: a line has
/// one, because the names and calls of a line that carry the same tuple are one tuple to the reader.
/// </remarks>
internal sealed class UsePlaces
{
    private readonly SortedDictionary<int, UsePlace> _places = new SortedDictionary<int, UsePlace>();
    private readonly HashSet<int> _writtenTuples = new HashSet<int>();
    private bool _hasOnePlacePerLine;

    public UsePlaces(UseTarget target)
    {
        Target = target;
    }

    /// <summary>What the places use.</summary>
    public UseTarget Target { get; }

    /// <summary>Records a use, joining what syntax and operations find at the same place.</summary>
    public void Add(int position, UsePlace place)
    {
        if(_places.TryGetValue(position, out var known))
            place = known.Join(place);

        _places[position] = place;
    }

    /// <summary>
    /// Records a use of a tuple type. Its line keeps one place: the first where a tuple is written, or the first use.
    /// </summary>
    public void AddTuple(int position, UsePlace place, bool isWritten)
    {
        Add(position, place);
        _hasOnePlacePerLine = true;

        if(isWritten)
            _writtenTuples.Add(position);
    }

    /// <summary>
    /// The places as line and column with what is known of each, in file order.
    /// </summary>
    public IReadOnlyList<UseSpot> Spots(SyntaxTree tree, CancellationToken cancellation)
    {
        var spots = new List<UseSpot>();
        var written = _hasOnePlacePerLine ? OnePerLine(tree, cancellation) : _places;

        foreach(var place in written)
        {
            var start = tree.GetLineSpan(new TextSpan(place.Key, 0), cancellation).StartLinePosition;

            spots.Add(new UseSpot(start.Line + 1, start.Character + 1, place.Value));
        }

        return spots;
    }

    private SortedDictionary<int, UsePlace> OnePerLine(SyntaxTree tree, CancellationToken cancellation)
    {
        var lines = tree.GetText(cancellation).Lines;
        var kept = new SortedDictionary<int, UsePlace>();
        var keptLine = -1;
        var keptPosition = -1;

        foreach(var place in _places)
        {
            var line = lines.IndexOf(place.Key);

            if(line != keptLine)
            {
                keptLine = line;
                keptPosition = place.Key;
                kept[keptPosition] = place.Value;

                continue;
            }

            var joined = kept[keptPosition].Join(place.Value);
            var isFirstWritten = _writtenTuples.Contains(place.Key) && !_writtenTuples.Contains(keptPosition);

            if(isFirstWritten)
            {
                kept.Remove(keptPosition);
                keptPosition = place.Key;
            }

            kept[keptPosition] = joined;
        }

        return kept;
    }
}