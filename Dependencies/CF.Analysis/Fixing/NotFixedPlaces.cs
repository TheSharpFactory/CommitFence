using System.Collections.Generic;
using CF.Core.Fixes;

namespace CF.Analysis.Fixing;

/// <summary>
/// The places that were not fixed, each by where it starts in the original text and with its reason; a place has one reason.
/// </summary>
internal sealed class NotFixedPlaces
{
    private readonly Dictionary<int, string> _reasons = new Dictionary<int, string>();

    /// <summary>Notes the reason of a place; a later reason for the same place replaces the earlier.</summary>
    /// <param name="originalStart">Where the place starts in the original text.</param>
    /// <param name="reason">The reason, in plain words.</param>
    public void Note(int originalStart, string reason)
    {
        _reasons[originalStart] = reason;
    }

    /// <summary>The reason noted for a place, or nothing when none was.</summary>
    /// <param name="originalStart">Where the place starts in the original text.</param>
    public string Find(int originalStart)
    {
        if(_reasons.TryGetValue(originalStart, out var reason))
            return reason;

        return null;
    }

    /// <summary>Forgets a place.</summary>
    /// <param name="originalStart">Where the place starts in the original text.</param>
    public void Forget(int originalStart)
    {
        _reasons.Remove(originalStart);
    }

    /// <summary>The places as the answer gives them: by line and column in the original text, in the order they stand.</summary>
    /// <param name="original">The original text, walked.</param>
    public List<PlaceNotFixed> ToAnswer(FixWalk original)
    {
        var starts = new List<int>(_reasons.Keys);
        var answer = new List<PlaceNotFixed>();

        starts.Sort();

        foreach(var start in starts)
        {
            answer.Add(new PlaceNotFixed(original.LineOf(start), original.ColumnOf(start), _reasons[start]));
        }

        return answer;
    }
}