using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What every pass of one run shares: what was asked, the original text, how positions moved, and what is known of each place.
/// </summary>
internal sealed class FixContext
{
    public FixContext(FixInput input, FixWalk original)
    {
        Input = input;
        Original = original;
        Trail = new PositionTrail();
        Reasons = new NotFixedPlaces();
        Taken = new List<TakenPlace>();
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
}