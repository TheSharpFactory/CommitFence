using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>Turns a repository's local history into the numbers for Dashboard and stats.</summary>
public sealed class StatsService : IStatsService
{
    private static int Days { get; } = 30;

    private static readonly FrozenDictionary<string, StatsRule> _productFindings = BuildProductFindings();

    private readonly IGit _git;
    private readonly IClock _clock;
    private readonly IReviewHistory _history;
    private readonly IRuleService _rules;

    /// <summary>Creates the dashboard statistics service.</summary>
    /// <param name="git">Git access for finding the repository.</param>
    /// <param name="clock">The clock and local time conversion.</param>
    /// <param name="history">The recorded push reviews.</param>
    /// <param name="rules">The repository's current code and tool rules.</param>
    public StatsService(IGit git, IClock clock, IReviewHistory history, IRuleService rules)
    {
        _git = git;
        _clock = clock;
        _history = history;
        _rules = rules;
    }

    private static FrozenDictionary<string, StatsRule> BuildProductFindings()
    {
        // History matches rule IDs without case, including IDs from external tools.
        var findings = new Dictionary<string, StatsRule>(StringComparer.OrdinalIgnoreCase)
        {
            [StatsRule.LayerDirectionId] = new StatsRule(StatsRule.LayerDirectionId, "A use breaks a direction", false, Severity.Block),
            [StatsRule.MissingExemptionReasonId] = new StatsRule(StatsRule.MissingExemptionReasonId, "An exemption needs a reason", false, Severity.Block)
        };

        return findings.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public StatsReport Read(string folder)
    {
        var repository = _git.FindRepository(folder);

        if(repository == null)
            return null;

        var today = DateOnly.FromDateTime(_clock.Now.Date);
        var first = today.AddDays(1 - Days);
        var stored = _history.Read(repository);
        var recent = RecentReviews(stored.Records, first, today, out var oldest);
        var days = DaysFrom(first, recent);
        var totals = CountFindings(recent, out var ids);
        var known = CurrentRules(SettingsFileName.PathIn(repository.WorkFolder));
        var broken = BrokenRules(totals, ids, known);
        var never = NeverFired(known, totals, out var inForce);

        return new StatsReport
        {
            Days = days,
            Oldest = oldest,
            UnreadableLines = stored.UnreadableLines,
            Timing = StatsTimings.From(TimedReviewsOf(recent)),
            MostBroken = broken,
            NeverFired = never,
            RulesInForce = inForce,
            ReadError = stored.ReadError,
            Sources = SourceCounts(recent)
        };
    }

    private List<StatsLocalReview> RecentReviews(IReadOnlyList<ReviewRecord> records, DateOnly first, DateOnly today, out DateOnly? oldest)
    {
        var recent = new List<StatsLocalReview>();

        oldest = null;

        foreach(var record in records)
        {
            var review = new StatsLocalReview(record, _clock.ToLocalTime(record.EndedAt));
            var date = review.Date;

            if(!oldest.HasValue || date < oldest.Value)
                oldest = date;

            if(date >= first && date <= today)
                recent.Add(review);
        }

        return recent;
    }

    private static Dictionary<string, long> CountFindings(List<StatsLocalReview> reviews, out List<string> ids)
    {
        // Keep the spelling of the first occurrence, even when later records use different casing.
        var totals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        ids = new List<string>();

        foreach(var review in reviews)
        {
            foreach(var finding in review.Record.Findings)
            {
                if(!totals.TryGetValue(finding.RuleId, out var count))
                    ids.Add(finding.RuleId);

                totals[finding.RuleId] = count + finding.Count;
            }
        }

        return totals;
    }

    private static List<StatsFindingCount> BrokenRules(Dictionary<string, long> totals, List<string> ids, List<StatsRule> known)
    {
        // A display definition matches the case-insensitive ID in the history. The first definition takes precedence.
        var byId = new Dictionary<string, StatsRule>(StringComparer.OrdinalIgnoreCase);

        foreach(var rule in known)
        {
            if(rule.Id != null)
                byId.TryAdd(rule.Id, rule);
        }

        var rows = new List<StatsFindingCount>();

        foreach(var id in ids)
        {
            if(!_productFindings.TryGetValue(id, out var rule))
                byId.TryGetValue(id, out rule);

            rows.Add(new StatsFindingCount(id, totals[id], rule));
        }

        StableSort.Sort(rows, CompareFindings);

        return rows;
    }

    private static int CompareFindings(StatsFindingCount left, StatsFindingCount right)
    {
        var byCount = right.Count.CompareTo(left.Count);

        if(byCount != 0)
            return byCount;

        return string.CompareOrdinal(left.Id, right.Id);
    }

    private static List<StatsRule> NeverFired(List<StatsRule> known, Dictionary<string, long> totals, out int inForce)
    {
        var never = new List<StatsRule>();

        inForce = 0;

        foreach(var rule in known)
        {
            if(!rule.Effect.HasValue)
                continue;

            inForce++;

            if(!totals.ContainsKey(rule.Id))
                never.Add(rule);
        }

        return never;
    }

    private static List<StatsSourceCount> SourceCounts(List<StatsLocalReview> reviews)
    {
        var totals = new Dictionary<ReviewSource, StatsSourceCount>();
        var sources = new List<ReviewSource>();

        foreach(var review in reviews)
        {
            var source = review.Record.Source;
            var blocked = review.Record.Outcome == RecordedReviewOutcome.Blocked ? 1 : 0;

            if(totals.TryGetValue(source, out var count))
            {
                totals[source] = new StatsSourceCount(source, count.Total + 1, count.Blocked + blocked);
            }
            else
            {
                totals.Add(source, new StatsSourceCount(source, 1, blocked));
                sources.Add(source);
            }
        }

        StableSort.Sort(sources, CompareSources);

        var ordered = new List<StatsSourceCount>();

        foreach(var source in sources)
        {
            ordered.Add(totals[source]);
        }

        return ordered;
    }

    private static int CompareSources(ReviewSource left, ReviewSource right)
    {
        return left.CompareTo(right);
    }

    private static List<StatsTimedReview> TimedReviewsOf(List<StatsLocalReview> reviews)
    {
        var timed = new List<StatsTimedReview>();

        foreach(var review in reviews)
        {
            var time = new StatsReviewTime(review.EndedAt, review.Record.DurationMilliseconds, review.Record.FilesReviewed);

            timed.Add(new StatsTimedReview(time, review.Record.Full));
        }

        return timed;
    }

    private static List<StatsDay> DaysFrom(DateOnly first, List<StatsLocalReview> recent)
    {
        var refused = new int[Days];
        var incomplete = new int[Days];
        var allowed = new int[Days];

        foreach(var review in recent)
        {
            var day = review.Date.DayNumber - first.DayNumber;

            switch(review.Record.Outcome)
            {
                case RecordedReviewOutcome.Blocked:
                    refused[day]++;
                    break;
                case RecordedReviewOutcome.Incomplete:
                    incomplete[day]++;
                    break;
                case RecordedReviewOutcome.Warned:
                case RecordedReviewOutcome.Clean:
                    allowed[day]++;
                    break;
            }
        }

        var days = new List<StatsDay>(Days);

        for(var i = 0; i < Days; i++)
        {
            days.Add(new StatsDay(first.AddDays(i), refused[i], incomplete[i], allowed[i]));
        }

        return days;
    }

    private List<StatsRule> CurrentRules(string settingsPath)
    {
        var current = new List<StatsRule>();

        try
        {
            var teamRules = new List<StatsRule>();

            foreach(var rule in _rules.ListRules(settingsPath))
            {
                teamRules.Add(new StatsRule(rule.Id, rule.Title, false, rule.Enabled ? rule.Severity : null));
            }

            current.AddRange(teamRules);
        }
        catch(SettingsException)
        {
            // The recorded findings still have identifiers when the working settings cannot be read.
        }

        try
        {
            current.AddRange(CurrentFileRules(settingsPath));
        }
        catch(Exception exception) when(exception is RuleChangeException || exception is SettingsException)
        {
            // The history can also be read before the current file rules are available.
        }

        return current;
    }

    private List<StatsRule> CurrentFileRules(string settingsPath)
    {
        var files = new List<FileRule>();

        foreach(var listing in _rules.ListFileRules(settingsPath))
        {
            files.AddRange(listing.Rules);
        }

        StableSort.Sort(files, CompareFileRules);

        var current = new List<StatsRule>();

        foreach(var rule in files)
        {
            var place = rule.ListedPlace;
            var severity = place != null && place.State == FileRuleState.On ? place.Severity : null;

            current.Add(new StatsRule(rule.Id, rule.Title, true, severity));
        }

        return current;
    }

    private static int CompareFileRules(FileRule left, FileRule right)
    {
        return string.CompareOrdinal(left.Id, right.Id);
    }
}