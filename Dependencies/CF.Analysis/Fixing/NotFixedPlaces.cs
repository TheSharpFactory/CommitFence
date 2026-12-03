using System;
using System.Collections.Generic;
using CF.Core.Fixes;

namespace CF.Analysis.Fixing;

/// <summary>
/// The places that were not fixed, each by its key (where it starts in the original text, its kind) and with its reason; a place
/// has one reason.
/// </summary>
internal sealed class NotFixedPlaces
{
    private readonly Dictionary<string, PlaceKey> _keys = new Dictionary<string, PlaceKey>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _reasons = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>How many places have a reason.</summary>
    public int Count
    {
        get
        {
            return _reasons.Count;
        }
    }

    /// <summary>Notes the reason of a place; a later reason for the same place replaces the earlier.</summary>
    /// <param name="key">The place.</param>
    /// <param name="reason">The reason, in plain words.</param>
    public void Note(PlaceKey key, string reason)
    {
        _keys[key.Id] = key;
        _reasons[key.Id] = reason;
    }

    /// <summary>The reason noted for a place, or nothing when none was.</summary>
    /// <param name="key">The place.</param>
    public string Find(PlaceKey key)
    {
        if(_reasons.TryGetValue(key.Id, out var reason))
            return reason;

        return null;
    }

    /// <summary>Forgets a place.</summary>
    /// <param name="key">The place.</param>
    public void Forget(PlaceKey key)
    {
        _keys.Remove(key.Id);
        _reasons.Remove(key.Id);
    }

    /// <summary>Notes every place of another list, with its reason.</summary>
    /// <param name="other">The places to copy.</param>
    public void CopyFrom(NotFixedPlaces other)
    {
        foreach(var pair in other._keys)
        {
            Note(pair.Value, other._reasons[pair.Key]);
        }
    }

    /// <summary>The reason of the place that stands first in the text; nothing when no place has one.</summary>
    public string FirstReason()
    {
        var keys = new List<PlaceKey>(_keys.Values);

        if(keys.Count == 0)
            return null;

        keys.Sort(new PlaceKeyOrder());

        return _reasons[keys[0].Id];
    }

    /// <summary>The places as the answer gives them: by line and column in the original text, in the order they stand.</summary>
    /// <param name="original">The original text, walked.</param>
    public List<PlaceNotFixed> ToAnswer(FixWalk original)
    {
        var keys = new List<PlaceKey>(_keys.Values);
        var answer = new List<PlaceNotFixed>();

        keys.Sort(new PlaceKeyOrder());

        foreach(var key in keys)
        {
            answer.Add(new PlaceNotFixed(original.LineOf(key.Start), original.ColumnOf(key.Start), _reasons[key.Id]));
        }

        return answer;
    }
}