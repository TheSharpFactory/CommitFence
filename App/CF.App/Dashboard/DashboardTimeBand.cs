using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>The text and bar of a band of time.</summary>
internal sealed record DashboardTimeBand
{
    public DashboardTimeBand(string label, int count, double share)
    {
        Label = label;
        Count = count;
        Share = share;
    }

    public string Label { get; }

    public int Count { get; }

    public double Share { get; }

    public bool HasBar
    {
        get { return Count > 0; }
    }

    public string SpokenName
    {
        get { return $"{Label}, {Count} {(Count == 1 ? "review" : "reviews")}"; }
    }

    public static IReadOnlyList<DashboardTimeBand> Of(StatsTiming timing)
    {
        var maximum = 0;

        foreach(var band in timing.Bands)
        {
            if(band.Count > maximum)
                maximum = band.Count;
        }

        var rows = new List<DashboardTimeBand>(timing.Bands.Count);

        foreach(var band in timing.Bands)
        {
            var share = maximum == 0 ? 0 : (double)band.Count / maximum;

            rows.Add(new DashboardTimeBand(band.Label, band.Count, share));
        }

        return rows;
    }

    public static string Summary(StatsTiming timing)
    {
        var times = new List<string>();

        if(timing.TypicalMilliseconds.HasValue)
            times.Add($"**{StatsTiming.Seconds(timing.TypicalMilliseconds.Value)}** typical");

        if(timing.Slowest != null)
            times.Add($"**{StatsTiming.Seconds(timing.Slowest.Milliseconds)}** slowest");

        return string.Join(", ", times);
    }

    public static string Slowest(StatsTiming timing)
    {
        if(timing.Slowest == null)
            return string.Empty;

        return $"The slowest: **{StatsTiming.Seconds(timing.Slowest.Milliseconds)}**, {timing.Slowest.Details()}";
    }
}