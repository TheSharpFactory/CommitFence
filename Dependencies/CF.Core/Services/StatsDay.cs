using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Review;

namespace CF.Core.Services;

/// <summary>The number of push reviews of each outcome on a local day.</summary>
public sealed record StatsDay
{
    /// <summary>Creates a stats day.</summary>
    /// <param name="date">The local calendar date.</param>
    /// <param name="refused">The number of refused reviews.</param>
    /// <param name="incomplete">The number of incomplete reviews.</param>
    /// <param name="allowed">The number of allowed reviews.</param>
    public StatsDay(DateOnly date, int refused, int incomplete, int allowed)
    {
        Date = date;
        Refused = refused;
        Incomplete = incomplete;
        Allowed = allowed;
    }

    /// <summary>The local calendar date.</summary>
    public DateOnly Date { get; init; }

    /// <summary>The number of refused reviews.</summary>
    public int Refused { get; init; }

    /// <summary>The number of incomplete reviews.</summary>
    public int Incomplete { get; init; }

    /// <summary>The number of allowed reviews.</summary>
    public int Allowed { get; init; }

    /// <summary>The number of reviews in the three groups.</summary>
    public int Total { get { return Refused + Incomplete + Allowed; } }

    /// <summary>The review count for the chosen day.</summary>
    public string ReviewsText { get { return Total == 0 ? "No review" : $"{Total} {(Total == 1 ? "review" : "reviews")}"; } }

    /// <summary>The date for the chosen day.</summary>
    /// <param name="today">Whether the date represents today.</param>
    /// <returns>The formatted date label.</returns>
    public string Label(bool today)
    {
        return today ? "Today, " + Date.ToString("d MMM", CultureInfo.InvariantCulture) :
            Date.ToString("dddd d MMM", CultureInfo.InvariantCulture);
    }

    /// <summary>The counts with their labels, in chart order.</summary>
    /// <returns>The counts and their labels joined in chart order.</returns>
    public string CountsText()
    {
        var labels = new List<string>();

        foreach(var piece in Counts())
        {
            labels.Add($"{piece.Count} {piece.Label}");
        }

        return string.Join(", ", labels);
    }

    /// <summary>The groups with reviews and the mark shown for each.</summary>
    /// <returns>The positive counts by outcome, in chart order.</returns>
    public IReadOnlyList<StatsReviewCount> Counts()
    {
        var counts = new List<StatsReviewCount>();

        if(Refused > 0)
            counts.Add(new StatsReviewCount(ReviewOutcome.Blocked, Refused, "blocked"));

        if(Incomplete > 0)
            counts.Add(new StatsReviewCount(ReviewOutcome.Incomplete, Incomplete, "incomplete"));

        if(Allowed > 0)
            counts.Add(new StatsReviewCount(ReviewOutcome.Clean, Allowed, "allowed"));

        return counts;
    }
}