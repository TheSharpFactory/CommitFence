using System;
using System.Collections.Generic;
using System.Globalization;

namespace CF.Core.Services;

/// <summary>
/// The Dashboard and stats command's shared view of a repository's push reviews. A record, because a report is copied
/// with a value changed to show the same month another way.
/// </summary>
public sealed record StatsReport
{
    /// <summary>The explanation shown when there are no reviews.</summary>
    public static string EmptySentence { get; } = "This counts push reviews on this machine from the hook, the command line, and Review.";

    /// <summary>The heading shown when the history is empty.</summary>
    public static string EmptyHeading { get; } = "No reviews yet";

    /// <summary>The totals of each day of the period, oldest first. Always set and never empty: the period is read from it.</summary>
    public IReadOnlyList<StatsDay> Days { get; init; }

    /// <summary>The day of the oldest review in the history; no value when there is none.</summary>
    public DateOnly? Oldest { get; init; }

    /// <summary>How many lines of the history could not be read and are left out.</summary>
    public int UnreadableLines { get; init; }

    /// <summary>How long the reviews of the period took.</summary>
    public StatsTiming Timing { get; init; }

    /// <summary>The rules that found the most in the period, most first.</summary>
    public IReadOnlyList<StatsFindingCount> MostBroken { get; init; }

    /// <summary>The rules in force that found nothing in the period.</summary>
    public IReadOnlyList<StatsRule> NeverFired { get; init; }

    /// <summary>How many rules are in force.</summary>
    public int RulesInForce { get; init; }

    /// <summary>Why the history could not be read, or null when it was read.</summary>
    public string ReadError { get; init; }

    /// <summary>Review counts by source for the same period as the daily totals.</summary>
    public IReadOnlyList<StatsSourceCount> Sources { get; init; } = Array.Empty<StatsSourceCount>();

    /// <summary>
    /// The notice for a history that could not be read: in full when some of it was read, since the numbers may then leave
    /// reviews out, plain when none of it was. The reason is a clause of the sentence.
    /// </summary>
    public string ReadErrorNotice
    {
        get
        {
            if(ReadError == null)
                return null;

            var reason = Clause(ReadError);

            if(!Oldest.HasValue)
                return $"The history of reviews could not be read ({reason}).";

            return $"The history of reviews could not be read in full ({reason}), so the numbers below may leave reviews out.";
        }
    }

    /// <summary>Totals for the chart.</summary>
    public StatsDay Totals
    {
        get
        {
            var refused = 0;
            var incomplete = 0;
            var allowed = 0;

            foreach(var day in Days)
            {
                refused += day.Refused;
                incomplete += day.Incomplete;
                allowed += day.Allowed;
            }

            return new StatsDay(LastDay().Date, refused, incomplete, allowed);
        }
    }

    /// <summary>The date range shown in the screen head.</summary>
    public string Period
    {
        get
        {
            var first = Days[0].Date;
            var last = LastDay().Date;

            if(Oldest.HasValue && Oldest.Value > first && Oldest.Value <= last)
                first = Oldest.Value;

            return $"Reviews of pushes on this machine, {first.ToString("d MMM", CultureInfo.InvariantCulture)} to {last.ToString("d MMM", CultureInfo.InvariantCulture)}";
        }
    }

    /// <summary>The explanation of the damaged lines excluded from the report.</summary>
    public string UnreadableNotice
    {
        get
        {
            switch(UnreadableLines)
            {
                case 0:
                    return null;
                case 1:
                    return "1 review in the history could not be read and is left out.";
                default:
                    return $"{UnreadableLines} reviews in the history could not be read and are left out.";
            }
        }
    }

    /// <summary>How many active rules found nothing in the period.</summary>
    public string NeverFiredSentence
    {
        get
        {
            if(NeverFired.Count == 0)
                return "Every rule in force found something in 30 days.";

            return $"{NeverFired.Count} of the {RulesInForce} rules in force found nothing in 30 days.";
        }
    }

    private StatsDay LastDay()
    {
        return Days[Days.Count - 1];
    }

    /// <summary>A reason as the end of a sentence's clause: its first letter in lower case and its final stop removed.</summary>
    private static string Clause(string reason)
    {
        var text = reason.AsSpan().Trim().TrimEnd('.');

        if(text.Length == 0)
            return string.Empty;

        return char.ToLowerInvariant(text[0]) + text.Slice(1).ToString();
    }
}