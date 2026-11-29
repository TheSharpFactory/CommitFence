using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>Prints the same local push review history as Dashboard.</summary>
internal sealed class StatsCommand
{
    private readonly IStatsService _stats;
    private readonly CommandEnvironment _environment;

    public StatsCommand(IStatsService stats, CommandEnvironment environment)
    {
        _stats = stats;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        var showAll = args.Length == 2 && string.CompareOrdinal(args[1], "--all") == 0;

        if(args.Length != 1 && !showAll)
        {
            _environment.Error.WriteLine(UsageText.Text);
            return ExitCode.BadSettingsOrUsage;
        }

        var report = _stats.Read(_environment.CurrentFolder);

        if(report == null)
        {
            _environment.Error.WriteLine("The current folder is not inside a git repository.");
            return ExitCode.BadSettingsOrUsage;
        }

        var output = _environment.Output;

        WriteNotices(output, report);

        if(!report.Oldest.HasValue)
        {
            if(report.ReadError == null)
            {
                output.WriteLine(StatsReport.EmptyHeading);
                output.WriteLine(StatsReport.EmptySentence);
            }

            return ExitCode.Passed;
        }

        WriteReviews(output, report);
        WriteRules(output, report, showAll);
        WriteTimeBands(output, report);

        return ExitCode.Passed;
    }

    private static void WriteNotices(TextWriter output, StatsReport report)
    {
        var readError = report.ReadErrorNotice;

        if(readError != null)
            output.WriteLine(readError);

        var notice = report.UnreadableNotice;

        if(notice != null)
            output.WriteLine(notice);
    }

    private static void WriteTimeBands(TextWriter output, StatsReport report)
    {
        output.WriteLine("Time per review");

        foreach(var band in report.Timing.Bands)
        {
            output.WriteLine($"  {band.Label}: {band.Count}{(band.Note.Length == 0 ? string.Empty : " - " + band.Note)}");
        }
    }

    private static void WriteReviews(TextWriter output, StatsReport report)
    {
        output.WriteLine(report.Period);
        output.WriteLine($"{report.Totals.ReviewsText} in 30 days");

        if(report.Sources.Count > 0)
            output.WriteLine(string.Join(" ", DescribeSources(report.Sources)));

        if(report.Totals.Total > 0)
            output.WriteLine(report.Totals.CountsText());

        var times = DescribeTimes(report.Timing);

        if(times.Count > 0)
            output.WriteLine(string.Join(", ", times));

        foreach(var day in report.Days)
        {
            if(day.Total > 0)
                output.WriteLine(DescribeDay(report, day));
        }
    }

    private static List<string> DescribeSources(IReadOnlyList<StatsSourceCount> sources)
    {
        var descriptions = new List<string>();

        foreach(var source in sources)
        {
            descriptions.Add(DescribeSource(source));
        }

        return descriptions;
    }

    private static List<string> DescribeTimes(StatsTiming timing)
    {
        var times = new List<string>();
        var typical = timing.TypicalMilliseconds;

        if(typical.HasValue)
            times.Add(StatsTiming.Seconds(typical.Value) + " typical");

        var slowest = timing.Slowest;

        if(slowest != null)
            times.Add(StatsTiming.Seconds(slowest.Milliseconds) + " slowest");

        return times;
    }

    private static string DescribeDay(StatsReport report, StatsDay day)
    {
        var isToday = day.Date == report.Days[report.Days.Count - 1].Date;

        return $"  {day.Label(isToday)}: {day.ReviewsText}, {day.CountsText()}";
    }

    private static string DescribeSource(StatsSourceCount count)
    {
        switch(count.Source)
        {
            case ReviewSource.Hook:
                return $"From the hook: {count.Total} {(count.Total == 1 ? "review" : "reviews")}, {count.Blocked} blocked.";
            case ReviewSource.CommandLine:
                return $"From the command line: {count.Total}.";
            case ReviewSource.App:
                return $"From Review: {count.Total}.";
            default:
                throw new ArgumentOutOfRangeException(nameof(count));
        }
    }

    private static void WriteRules(TextWriter output, StatsReport report, bool showAll)
    {
        output.WriteLine("Most broken");
        output.WriteLine(report.MostBroken.Count == 0 ? "No findings in 30 days." :
            $"{report.MostBroken.Count} {(report.MostBroken.Count == 1 ? "rule had" : "rules had")} findings");

        foreach(var row in report.MostBroken)
        {
            output.WriteLine($"  {Describe(row.Id, row.Rule)}: {row.Count}");
        }

        output.WriteLine("Rules that never fired");
        output.WriteLine(report.NeverFiredSentence);

        var shown = showAll ? report.NeverFired.Count : 3;

        foreach(var rule in report.NeverFired.Take(shown))
        {
            output.WriteLine("  " + Describe(rule.Id, rule));
        }

        if(report.NeverFired.Count > shown)
            output.WriteLine($"  and {report.NeverFired.Count - shown} more: commitfence stats --all");
    }

    private static string Describe(string id, StatsRule rule)
    {
        var title = TitleOf(id, rule);

        if(rule == null || !rule.Effect.HasValue)
            return title;

        switch(rule.Effect.Value)
        {
            case Severity.Block:
                return title + " (Blocks)";
            case Severity.Warn:
                return title + " (Warns)";
            default:
                return title;
        }
    }

    private static string TitleOf(string id, StatsRule rule)
    {
        if(rule == null || rule.Title == null || rule.Title.Length == 0)
            return id;

        return id + " " + rule.Title;
    }
}