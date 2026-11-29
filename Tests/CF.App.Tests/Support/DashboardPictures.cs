using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Styling;
using CF.App.Dashboard;
using CF.App.Shell;
using CF.App.Tests.Support.Screens;
using CF.Core.Findings;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>The Dashboard at both widths, with a month's history and before its first review.</summary>
internal static class DashboardPictures
{
    private static readonly DateOnly _start = new DateOnly(2026, 10, 26);

    private static readonly DayOutcomeCounts[] _days = new DayOutcomeCounts[]
    {
        new DayOutcomeCounts { Allowed = 3, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 4, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 2, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 0, Incomplete = 1 },
        new DayOutcomeCounts { Allowed = 2, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 0, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 1, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 4, Refused = 2, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 2, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 0, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 0, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 4, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 0, Incomplete = 1 },
        new DayOutcomeCounts { Allowed = 4, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 2, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 0, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 0, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 4, Refused = 2, Incomplete = 1 },
        new DayOutcomeCounts { Allowed = 3, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 4, Refused = 1, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 2, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 0, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 1, Refused = 0, Incomplete = 0 },
        new DayOutcomeCounts { Allowed = 3, Refused = 0, Incomplete = 1 },
        new DayOutcomeCounts { Allowed = 2, Refused = 1, Incomplete = 0 }
    };

    public static async Task SaveAsync(string folder, string theme)
    {
        using(var shell = new ShellHost(new ShellHostParts { RepositoryName = "CommitFence" }))
        {
            shell.Stats.Report = Month();
            shell.Model.CurrentScreen = Screen.Dashboard;
            await shell.Model.Dashboard.AgainCommand.ExecutionTask;

            var window = new MainWindow
            {
                DataContext = shell.Model,
                Width = 1440,
                Height = 900,
                RequestedThemeVariant = ThemeVariant.Dark
            };

            using(var host = new ViewHost(window))
            {
                host.Save(folder, $"dashboard-{theme}-1440.png");
                window.Height = 1200;
                host.Save(folder, $"dashboard-full-{theme}-1440.png");
                window.Height = 900;

                var chart = host.Find<DashboardChart>(ShownControl.Matches);

                chart.Focus(NavigationMethod.Tab);

                for(var i = 0; i < 7; i++)
                {
                    host.Press(PhysicalKey.ArrowLeft);
                }

                host.Save(folder, $"dashboard-day-{theme}-1440.png");
                host.Press(PhysicalKey.End);
                window.Focusable = true;
                window.Focus(NavigationMethod.Pointer);
                window.Width = 760;
                window.Height = 1000;
                host.Save(folder, $"dashboard-{theme}-760.png");
                window.Height = 1800;
                host.Save(folder, $"dashboard-full-{theme}-760.png");

                var days = shell.Stats.Report.Days.ToList();
                var lastIndex = days.Count - 1;
                var lastDay = days[lastIndex];

                days[lastIndex] = lastDay with { Refused = 9, Incomplete = 2, Allowed = 30 };

                var timing = shell.Stats.Report.Timing;
                var bands = timing.Bands.ToList();

                bands[1] = bands[1] with { Count = bands[1].Count + days[lastIndex].Total - lastDay.Total };
                shell.Stats.Report = shell.Stats.Report with { Days = days, Timing = timing with { Bands = bands }, ReadError = "The read was interrupted." };
                await shell.Model.Dashboard.AgainCommand.ExecuteAsync(null);
                window.Width = 1440;
                window.Height = 900;
                host.Save(folder, $"dashboard-busy-day-read-error-{theme}-1440.png");
                window.Width = 760;
                window.Height = 1000;
                host.Save(folder, $"dashboard-busy-day-read-error-{theme}-760.png");
                window.Width = 1440;
                window.Height = 900;
                shell.Stats.Report = Month();
                await shell.Model.Dashboard.AgainCommand.ExecuteAsync(null);
                shell.Model.Dashboard.ShowBrokenCommand.Execute(null);
                host.Pump();

                var dashboard = host.Find<DashboardView>(ShownControl.Matches);

                dashboard.BrokenList.ScrollIntoView(shell.Model.Dashboard.BrokenRows.Count - 1);
                host.Save(folder, $"dashboard-all-broken-{theme}-1440.png");

                shell.Stats.Report = shell.Stats.Report with { Oldest = null };
                await shell.Model.Dashboard.AgainCommand.ExecuteAsync(null);
                window.Width = 1440;
                window.Height = 900;
                host.Save(folder, $"dashboard-empty-{theme}-1440.png");
            }
        }
    }

    public static StatsReport Month()
    {
        return new StatsReport
        {
            Days = DaysOfTheMonth(),
            Oldest = _start,
            UnreadableLines = 0,
            Timing = TimingOfTheMonth(),
            MostBroken = MostBrokenRules(),
            NeverFired = NeverFiredRules(),
            RulesInForce = 47
        };
    }

    private static List<StatsDay> DaysOfTheMonth()
    {
        var days = new List<StatsDay>();

        for(var i = 0; i < _days.Length; i++)
        {
            var counts = _days[i];

            days.Add(new StatsDay(_start.AddDays(i), counts.Refused, counts.Incomplete, counts.Allowed));
        }

        return days;
    }

    private static StatsTiming TimingOfTheMonth()
    {
        return new StatsTiming(6400, new StatsReviewTime(new DateTimeOffset(2026, 11, 17, 9, 12, 0, TimeSpan.Zero), 48000, 38),
        new StatsTimeBand[] {
            new StatsTimeBand("Under 5 s", 15, "5 of them quick reviews, which build nothing"),
            new StatsTimeBand("5 to 10 s", 65, "Typical: 6.4 s"),
            new StatsTimeBand("10 to 20 s", 2, "12 s and 18 s"),
            new StatsTimeBand("Over 20 s", 2, "27 s, and the slowest: 48 s, Tue 17 Nov, 09:12, 38 files")
        });
    }

    private static List<StatsFindingCount> MostBrokenRules()
    {
        return new List<StatsFindingCount>
        {
            Broken("IDE0055", "Fix formatting", 31, Severity.Block),
            Broken("TEAM001", "No braces around a single-line if", 17, Severity.Block),
            Broken("CA1822", "Mark members as static", 12, Severity.Warn),
            Broken("IDE0005", "Remove unnecessary usings", 9, null),
            Broken("TEAM011", "Only public and private methods inside an internal class", 6, Severity.Block),
            Broken("IDE0051", "Remove unused private members", 4, Severity.Warn),
            Broken("CA1068", "CancellationToken parameters must come last", 3, Severity.Warn),
            Broken("TEAM012", "Use IClock, not DateTime.Now", 2, Severity.Block),
            Broken("CA1000", "Do not declare static members on generic types", 1, Severity.Block),
            Broken("CA1024", "Use properties where appropriate", 1, Severity.Warn),
            Broken("CA1816", "Call GC.SuppressFinalize correctly", 1, Severity.Warn),
            new StatsFindingCount("OLD001", 1, null)
        };
    }

    private static List<StatsRule> NeverFiredRules()
    {
        var never = new List<StatsRule>
        {
            new StatsRule("TEAM013", "Core uses no file, process or network API", false, Severity.Block),
            new StatsRule("CA1010", "Collections should implement generic interface", true, Severity.Warn),
            new StatsRule("CA1050", "Declare types in namespaces", true, Severity.Block)
        };

        for(var i = 0; i < 29; i++)
        {
            never.Add(new StatsRule($"IDE{1000 + i}", "Check this project's code style", true, Severity.Warn));
        }

        return never;
    }

    private static StatsFindingCount Broken(string id, string title, long count, Severity? effect)
    {
        return new StatsFindingCount(id, count, new StatsRule(id, title, !id.StartsWith("TEAM", StringComparison.Ordinal), effect));
    }
}