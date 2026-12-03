using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What every pass of one run shares: what was asked, the original text, how positions moved, and what is known of each place.
/// </summary>
internal sealed class FixContext
{
    public FixContext(FixInput input, FixWalk original, NotFixedPlaces excluded)
    {
        Input = input;
        Original = original;
        Trail = new PositionTrail();
        Reasons = new NotFixedPlaces();
        Taken = new List<TakenPlace>();
        Excluded = excluded;
        OriginalPlaces = KeysOfBrokenPlaces(original, input);
        Origins = new PlaceOrigins(OriginalPlaces, Trail);

        Reasons.CopyFrom(excluded);
    }

    /// <summary>What the fix is asked.</summary>
    public FixInput Input { get; }

    /// <summary>The original text, walked.</summary>
    public FixWalk Original { get; }

    /// <summary>How the positions moved in the passes so far.</summary>
    public PositionTrail Trail { get; }

    /// <summary>The reason of each place not fixed, by where it starts in the original text; the last one known.</summary>
    public NotFixedPlaces Reasons { get; }

    /// <summary>Every place whose changes were taken, in the order they were taken.</summary>
    public List<TakenPlace> Taken { get; }

    /// <summary>The places this run leaves alone, each with the reason it was left; they are not written.</summary>
    public NotFixedPlaces Excluded { get; }

    /// <summary>The places of the original text that break the rule.</summary>
    public IReadOnlyList<PlaceKey> OriginalPlaces { get; }

    /// <summary>Where the places of the text now started in the original text.</summary>
    public PlaceOrigins Origins { get; }

    /// <summary>The key of a place of the text now: what it is and where it started in the original text.</summary>
    /// <param name="place">The place, read from the text now.</param>
    public PlaceKey KeyOf(BrokenPlace place)
    {
        var kind = PlaceKey.KindOf(place.Artifact);

        return new PlaceKey(kind, Origins.OriginOf(kind, place.Start));
    }

    /// <summary>Whether the line of a place, counted in the original text, is one the fix leaves alone.</summary>
    /// <param name="originalStart">Where the place starts in the original text.</param>
    public bool IsLeftAlone(int originalStart)
    {
        var line = Original.LineOf(originalStart);

        foreach(var left in Input.LinesToLeaveAlone)
        {
            if(left == line)
                return true;
        }

        return false;
    }

    private static List<PlaceKey> KeysOfBrokenPlaces(FixWalk original, FixInput input)
    {
        var keys = new List<PlaceKey>();

        foreach(var place in BrokenPlaces.Find(original, input.Rule))
        {
            keys.Add(PlaceKey.Of(place.Artifact, place.Start));
        }

        return keys;
    }
}