using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Meaning;

/// <summary>
/// The places where one target is used and the spelling of the simple name at each place, in file order.
/// </summary>
internal sealed class UsePlaces
{
    private readonly SortedDictionary<int, string> _places = new SortedDictionary<int, string>();

    /// <summary>Records a use, preferring a written name when syntax and operations find the same target at the same place.</summary>
    public void Add(int position, string writtenName)
    {
        if(writtenName.Length > 0 || !_places.ContainsKey(position))
            _places[position] = writtenName;
    }

    /// <summary>Writes the positions as line and column pairs and the names as a parallel list.</summary>
    public string ToText(SyntaxTree tree, CancellationToken cancellation)
    {
        var positions = new StringBuilder();
        var names = new StringBuilder();
        var namesEnd = 0;
        foreach(var place in _places)
        {
            if(positions.Length > 0)
            {
                positions.Append(',');
                names.Append(',');
            }

            var start = tree.GetLineSpan(new TextSpan(place.Key, 0), cancellation).StartLinePosition;
            positions.Append((start.Line + 1).ToString(CultureInfo.InvariantCulture));
            positions.Append(':');
            positions.Append((start.Character + 1).ToString(CultureInfo.InvariantCulture));

            if(place.Value.Length > 0)
            {
                names.Append(place.Value);
                namesEnd = names.Length;
            }
        }

        return FactText.Join(positions.ToString(), names.ToString(0, namesEnd));
    }
}