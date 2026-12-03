using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Finds the places of a fix that cannot be kept when the proofs fail for the whole. The proofs do not say which place failed,
/// so a part of the places that were taken is run and proven on its own; a part that passes is kept, a part that fails is cut in
/// two, and a single place that fails is the one to leave alone. The search stops after a number of runs; the places not looked
/// at by then are left alone too, with a reason that says so. Every run leaves alone the places the run was already told to.
/// </summary>
internal sealed class PlaceSearch
{
    private static int MaxRuns { get; } = 64;

    private readonly FixInput _input;
    private readonly FixWalk _original;
    private readonly SourceCodeKind _kind;
    private readonly NotFixedPlaces _excluded;
    private readonly NotFixedPlaces _left = new NotFixedPlaces();
    private readonly List<PlaceKey> _candidates = new List<PlaceKey>();
    private int _runs;

    /// <param name="input">What the fix is asked.</param>
    /// <param name="original">The original text, walked.</param>
    /// <param name="kind">Whether the text is read as a file or as a script.</param>
    /// <param name="excluded">The places every run leaves alone, each with its reason.</param>
    public PlaceSearch(FixInput input, FixWalk original, SourceCodeKind kind, NotFixedPlaces excluded)
    {
        _input = input;
        _original = original;
        _kind = kind;
        _excluded = excluded;
    }

    /// <summary>How many places the search looked at: those the failed attempt took.</summary>
    public int CandidateCount
    {
        get
        {
            return _candidates.Count;
        }
    }

    /// <summary>The places the search stopped before looking at, each with the reason that says so.</summary>
    public NotFixedPlaces NotTried { get; } = new NotFixedPlaces();

    /// <summary>
    /// The places that cannot be kept, each with the reason of the proof that failed with it on its own, or with the reason that
    /// the search stopped before it.
    /// </summary>
    /// <param name="failed">The attempt that failed a proof.</param>
    public NotFixedPlaces Find(FixAttempt failed)
    {
        foreach(var place in failed.Context.Taken)
        {
            if(!Has(_candidates, place.Key))
                _candidates.Add(place.Key);
        }

        Cut(_candidates, failed.Failure);

        return _left;
    }

    // The places are known to fail together.
    private void Cut(List<PlaceKey> places, string failure)
    {
        if(places.Count == 1)
        {
            _left.Note(places[0], failure);

            return;
        }

        var half = places.Count / 2;

        Try(places.GetRange(0, half));
        Try(places.GetRange(half, places.Count - half));
    }

    private void Try(List<PlaceKey> part)
    {
        if(_runs >= MaxRuns)
        {
            LeaveAlone(part);

            return;
        }

        var attempt = RunOnly(part);

        if(attempt.Failure != null)
            Cut(part, attempt.Failure);
    }

    private void LeaveAlone(List<PlaceKey> part)
    {
        foreach(var key in part)
        {
            _left.Note(key, RunReasons.NotTried());
            NotTried.Note(key, RunReasons.NotTried());
        }
    }

    // A run in which only these of the candidate places are written.
    private FixAttempt RunOnly(List<PlaceKey> part)
    {
        var others = new NotFixedPlaces();

        others.CopyFrom(_excluded);

        foreach(var key in _candidates)
        {
            if(!Has(part, key))
                others.Note(key, RunReasons.StillBroken());
        }

        var attempt = new FixAttempt(_input, _original, _kind, others);

        attempt.Run();

        _runs++;

        return attempt;
    }

    private static bool Has(List<PlaceKey> keys, PlaceKey key)
    {
        foreach(var known in keys)
        {
            if(string.CompareOrdinal(known.Id, key.Id) == 0)
                return true;
        }

        return false;
    }
}