using System.Collections.Generic;
using CF.Core.Collections;

namespace CF.Core.Services;

/// <summary>Groups reviews by elapsed time and describes the median and the slow tail.</summary>
internal static class StatsTimings
{
    public static StatsTiming From(IReadOnlyList<StatsTimedReview> reviews)
    {
        var full = new List<long>();
        var slowest = (StatsReviewTime)null;
        var quick = 0;
        var byBand = new List<StatsReviewTime>[]
        {
            new List<StatsReviewTime>(),
            new List<StatsReviewTime>(),
            new List<StatsReviewTime>(),
            new List<StatsReviewTime>()
        };

        foreach(var review in reviews)
        {
            var time = review.Time;
            var band = BandOf(time.Milliseconds);

            byBand[band].Add(time);

            if(review.Full)
            {
                full.Add(time.Milliseconds);
            }
            else if(band == 0)
            {
                quick++;
            }

            if(slowest == null || CompareByDurationAndEnd(time, slowest) > 0)
                slowest = time;
        }

        StableSort.Sort(full, CompareMilliseconds);

        var typical = Median(full);
        var quickNote = quick == 0 ? string.Empty : $"{quick} of them quick {(quick == 1 ? "review" : "reviews")}, which build nothing";
        var bands = new List<StatsTimeBand>
        {
            new StatsTimeBand("Under 5 s", byBand[0].Count, Notes(typical, 0, WithSlowest(quickNote, byBand[0], slowest))),
            new StatsTimeBand("5 to 10 s", byBand[1].Count, Notes(typical, 1, WithSlowest(string.Empty, byBand[1], slowest))),
            new StatsTimeBand("10 to 20 s", byBand[2].Count, Notes(typical, 2, Middle(byBand[2], slowest))),
            new StatsTimeBand("Over 20 s", byBand[3].Count, Notes(typical, 3, Slow(byBand[3], slowest)))
        };

        return new StatsTiming(typical, slowest, bands);
    }

    private static double? Median(List<long> full)
    {
        if(full.Count == 0)
            return null;

        var middle = full.Count / 2;

        return full.Count % 2 == 0 ? (full[middle - 1] / 2.0) + (full[middle] / 2.0) : full[middle];
    }

    private static int BandOf(double milliseconds)
    {
        if(milliseconds < 5000)
            return 0;

        if(milliseconds < 10000)
            return 1;

        if(milliseconds <= 20000)
            return 2;

        return 3;
    }

    private static string Notes(double? typical, int band, string detail)
    {
        if(!typical.HasValue || BandOf(typical.Value) != band)
            return detail;

        var note = $"Typical: {StatsTiming.Seconds(typical.Value)}";

        return detail.Length == 0 ? note : detail + ". " + note;
    }

    private static string Middle(List<StatsReviewTime> times, StatsReviewTime slowest)
    {
        if(times.Count > 3)
            return WithSlowest(string.Empty, times, slowest);

        StableSort.Sort(times, CompareByDuration);

        var seconds = SecondsExceptSlowest(times, slowest);
        var names = JoinMiddleTimes(seconds);

        return WithSlowest(names, times, slowest);
    }

    private static string JoinMiddleTimes(List<string> seconds)
    {
        switch(seconds.Count)
        {
            case 1:
                return seconds[0];
            case 2:
                return $"{seconds[0]} and {seconds[1]}";
            case 3:
                return $"{seconds[0]}, {seconds[1]} and {seconds[2]}";
            default:
                return string.Empty;
        }
    }

    private static string Slow(List<StatsReviewTime> times, StatsReviewTime slowest)
    {
        StableSort.Sort(times, CompareByDurationAndEnd);

        var names = string.Join(", ", SecondsExceptSlowest(times, slowest));

        return WithSlowest(names, times, slowest);
    }

    private static List<string> SecondsExceptSlowest(List<StatsReviewTime> times, StatsReviewTime slowest)
    {
        var seconds = new List<string>();

        foreach(var time in times)
        {
            if(!ReferenceEquals(time, slowest))
                seconds.Add(StatsTiming.Seconds(time.Milliseconds));
        }

        return seconds;
    }

    private static string WithSlowest(string names, List<StatsReviewTime> band, StatsReviewTime slowest)
    {
        if(slowest == null)
            return names;

        foreach(var time in band)
        {
            if(!ReferenceEquals(time, slowest))
                continue;

            var details = $"slowest: {StatsTiming.Seconds(slowest.Milliseconds)}, {slowest.Details()}";

            return names.Length == 0 ? "The " + details : names + ", and the " + details;
        }

        return names;
    }

    private static int CompareMilliseconds(long left, long right)
    {
        return left.CompareTo(right);
    }

    private static int CompareByDuration(StatsReviewTime left, StatsReviewTime right)
    {
        return left.Milliseconds.CompareTo(right.Milliseconds);
    }

    private static int CompareByDurationAndEnd(StatsReviewTime left, StatsReviewTime right)
    {
        var byDuration = CompareByDuration(left, right);

        if(byDuration != 0)
            return byDuration;

        return left.EndedAt.CompareTo(right.EndedAt);
    }
}