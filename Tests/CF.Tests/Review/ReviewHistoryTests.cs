using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Cli.Commands;
using CF.Cli.Console;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>Push history recovery, isolation from verdicts, and the shared Dashboard numbers.</summary>
public sealed class ReviewHistoryTests
{
    private static readonly DateTimeOffset _today = new DateTimeOffset(2026, 11, 24, 0, 30, 0, TimeSpan.FromHours(2));
    private static string FilePath { get; } = "Core.cs";
    private static string Settings { get; } = "commitfence.json";
    private static readonly string[] _statsArguments = new string[] { "stats" };
    private static readonly string[] _statsAllArguments = new string[] { "stats", "--all" };
    private static readonly string[] _applyFixArguments = new string[] { "fix", "UNKNOWN", FilePath, "--apply" };
    private static readonly string[] _dryFixArguments = new string[] { "fix", "UNKNOWN", FilePath };
    private static readonly int[] _expectedBandCounts = new int[] { 1, 2, 1, 1 };
    private static readonly string[] _expectedNeverFired = new string[] { "TEAM011", "CA1822", "IDE0005", "IDE0055" };

    private static readonly ExpectedRuleHitCount[] _expectedMostBroken = new ExpectedRuleHitCount[]
    {
        new ExpectedRuleHitCount("TEAM010", 5L),
        new ExpectedRuleHitCount("REMOVED01", 2L),
        new ExpectedRuleHitCount("ALLOW001", 1L),
        new ExpectedRuleHitCount("ARCH001", 1L)
    };

    /// <summary>
    /// Only push reviews append to review history while whole, range, staged, and file reviews leave history unchanged.
    /// </summary>
    /// <param name="source">The review source attached to the push review.</param>
    [Theory]
    [InlineData(ReviewSource.Hook)]
    [InlineData(ReviewSource.CommandLine)]
    [InlineData(ReviewSource.App)]
    public void OnlyPushReviewsRecordTheFinishedFacts(ReviewSource source)
    {
        using(var harness = new ReviewHarness())
        {
            var history = new FileReviewHistory(new FixedDataFolder(Path.Combine(harness.Scratch, "history")));

            harness.History = history;
            var started = harness.Clock.Now;
            var spent = new ClockAdvance(harness.Clock, started.AddMilliseconds(6400));

            // no toolchain is asked: the time of the review passes while the files are compared with the commit
            harness.Fake.AfterComparison = spent.Run;
            harness.Languages = new List<ILanguage> { new TestLanguage(new FakeToolchain()) };
            var scope = PreparePush(harness, true).WithSource(source);
            var review = harness.Service();
            var result = review.ReviewChanges(harness.RepositoryFolder, scope, null);

            Assert.Equal(ReviewOutcome.Blocked, result.Outcome);
            var record = Assert.Single(history.Read(harness.Fake.Repository).Records);

            Assert.Equal(ReviewRecord.CurrentFormat, record.Format);
            Assert.Equal(started.AddMilliseconds(6400).ToUniversalTime(), record.EndedAt);
            Assert.Equal(TimeSpan.Zero, record.EndedAt.Offset);
            Assert.Equal(source, record.Source);
            Assert.Equal(RecordedReviewOutcome.Blocked, record.Outcome);
            Assert.Equal(6400, record.DurationMilliseconds);
            Assert.True(record.Full);
            Assert.Equal(1, record.FilesReviewed);
            Assert.Equal(new RecordedRuleCount("TEAM010", 1), Assert.Single(record.Findings));

            review.ReviewChanges(harness.RepositoryFolder, ReviewScope.ForWholeFolder(string.Empty), null);
            review.ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("before", "after"), null);
            harness.Fake.StagedTree = FakeGit.TreeIdOf("after");
            review.ReviewChanges(harness.RepositoryFolder, ReviewScope.ForStaged(), null);
            var file = Path.Combine(harness.RepositoryFolder, FilePath);

            review.ReviewFiles(Path.Combine(harness.RepositoryFolder, Settings), new FileToReview[] { new FileToReview(FilePath, file) });
            Assert.Equal(source, Assert.Single(history.Read(harness.Fake.Repository).Records).Source);
        }
    }

    /// <summary>
    /// A review is recorded as full when it was not asked quick, whether or not a build ran: a push review that made no build still
    /// counts for the typical time of the statistics. Only a push can be recorded, and a push is never asked quick.
    /// </summary>
    [Fact]
    public void AReviewThatWasNotAskedQuickIsRecordedFullEvenWhenNoBuildRan()
    {
        using(var harness = new ReviewHarness())
        {
            var history = new FileReviewHistory(new FixedDataFolder(Path.Combine(harness.Scratch, "history")));

            harness.History = history;
            harness.Languages = new List<ILanguage> { new TestLanguage(new FakeToolchain()) };
            var scope = PreparePush(harness, false);

            harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);

            var record = Assert.Single(history.Read(harness.Fake.Repository).Records);

            Assert.True(record.Full);
        }
    }

    /// <summary>
    /// Running <c>fix</c> leaves push history untouched and <c>stats</c> counts hook, CLI, and app reviews separately.
    /// </summary>
    /// <param name="apply">Whether <c>--apply</c> is passed to the <c>fix</c> command.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FixLeavesHistoryAloneAndStatsShowsWhereReviewsCameFrom(bool apply)
    {
        using(var harness = new ReviewHarness())
        {
            var history = new MemoryHistory();

            harness.History = history;
            var scope = PreparePush(harness, true);

            harness.Fake.Name("refs/remotes/origin/main", "before");
            var review = harness.Service();

            review.ReviewChanges(harness.RepositoryFolder, scope, null);
            review.ReviewChanges(harness.RepositoryFolder, scope.WithSource(ReviewSource.CommandLine), null);
            review.ReviewChanges(harness.RepositoryFolder, scope.WithSource(ReviewSource.App), null);
            using(var output = new StringWriter())
            {
                using(var error = new StringWriter())
                {
                    var environment = new CommandEnvironment
                    {
                        CurrentFolder = harness.RepositoryFolder,
                        ProgramFolder = "/program",
                        ProgramPath = "/program/commitfence",
                        Input = TextReader.Null,
                        Output = output,
                        Error = error,
                        ShowTrace = false
                    };
                    var data = new FixedDataFolder(Path.Combine(harness.Scratch, "data"));
                    var rules = new RuleService(harness.FileSystem, new FileSettingsLock(data), harness.Languages, new ICodeAnalysis[] { new CSharpCodeAnalysis() });
                    var stats = new StatsService(harness.Git, harness.Clock, history, rules);
                    var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
                    var services = new CommitFenceServices
                    {
                        Review = review,
                        Stats = stats,
                        Folders = new FolderService(harness.FileSystem, harness.Git),
                        Fixes = new FixService(harness.FileSystem, harness.Languages, analyses)
                    };
                    var runner = new CommandRunner(services, environment);

                    Assert.Equal(ExitCode.Blocked, runner.Run(apply ? _applyFixArguments : _dryFixArguments));
                    Assert.DoesNotContain("there is nothing to push", error.ToString(), StringComparison.Ordinal);
                    Assert.Equal(3, history.Appends);
                    Assert.Equal(ExitCode.Passed, runner.Run(_statsArguments));
                    Assert.Contains("3 reviews in 30 days\nFrom the hook: 1 review, 1 blocked. From the command line: 1. From Review: 1.",
                        output.ToString().ReplaceLineEndings("\n"), StringComparison.Ordinal);
                }
            }
        }
    }

    /// <summary>
    /// Failing to append history does not alter the review exit code or printed report.
    /// </summary>
    /// <param name="blocked">True to review a blocking change; false for a passing change.</param>
    /// <param name="exitCode">The expected review exit code.</param>
    [Theory]
    [InlineData(true, ExitCode.Blocked)]
    [InlineData(false, ExitCode.Passed)]
    public void HistoryFailureLeavesThePushAndItsPrintedReportAlone(bool blocked, ExitCode exitCode)
    {
        using(var baseline = new ReviewHarness())
        {
            var scope = PreparePush(baseline, blocked);
            var before = baseline.Service().ReviewChanges(baseline.RepositoryFolder, scope, null);

            using(var failing = new ReviewHarness())
            {
                var history = new MemoryHistory { Fail = true };

                failing.History = history;
                var after = failing.Service().ReviewChanges(failing.RepositoryFolder, PreparePush(failing, blocked), null);

                Assert.Equal(exitCode, before.ExitCode);
                Assert.Equal(exitCode, after.ExitCode);
                Assert.Equal(Print(before), Print(after));
                Assert.Equal(1, history.Appends);
            }
        }
    }

    /// <summary>
    /// Appending to a history file repairs missing trailing newlines and reading counts unreadable lines accurately.
    /// </summary>
    /// <param name="before">The pre-existing state of the history file.</param>
    /// <param name="count">The expected number of readable records after appending.</param>
    /// <param name="unreadable">The expected number of unreadable lines reported.</param>
    [Theory]
    [InlineData("complete", 2, 0)]
    [InlineData("torn", 1, 1)]
    [InlineData("unknown", 1, 1)]
    [InlineData("empty", 1, 0)]
    [InlineData("missing fields", 1, 1)]
    public void AppendRepairsTheLineBoundaryAndReadCountsUnreadableLines(string before, int count, int unreadable)
    {
        using(var temp = new TestFolder())
        {
            var repo = new RepositoryLocation(temp.Path, Path.Combine(temp.Path, ".git"));
            var history = new FileReviewHistory(new FixedDataFolder(temp.Path));
            var original = QuickEntry(_today, RecordedReviewOutcome.Clean, 2600);

            history.Append(repo, original);

            var path = Assert.Single(Directory.GetFiles(temp.Path, "history.jsonl", SearchOption.AllDirectories));
            var complete = File.ReadAllText(path).TrimEnd();
            var prefix = PrefixForState(before, complete);

            File.WriteAllText(path, prefix);

            var next = FullEntry(_today.AddDays(1), RecordedReviewOutcome.Warned, 8200);

            history.Append(repo, next);
            var read = history.Read(repo);

            Assert.Null(read.ReadError);
            Assert.Equal(unreadable, read.UnreadableLines);
            Assert.Equal(count, read.Records.Count);
            Assert.Equal(next.EndedAt, read.Records[read.Records.Count - 1].EndedAt);
            Assert.Equal(next.Outcome, read.Records[read.Records.Count - 1].Outcome);
            if(count == 2)
                Assert.Equal(original.EndedAt, read.Records[0].EndedAt);

            if(prefix.Length > 0)
                Assert.StartsWith(prefix + "\n", File.ReadAllText(path), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Missing history returns empty records without an error, whereas an unopenable history path surfaces a read error.
    /// </summary>
    [Fact]
    public void MissingHistoryIsEmptyButAnUnopenableHistoryHasAnError()
    {
        using(var temp = new TestFolder())
        {
            var repo = new RepositoryLocation(temp.Path, Path.Combine(temp.Path, ".git"));
            var history = new FileReviewHistory(new FixedDataFolder(temp.Path));
            var missing = history.Read(repo);

            Assert.Empty(missing.Records);
            Assert.Null(missing.ReadError);

            var path = Path.Combine(RepositoryDataFolder.For(temp.Path, repo), "history.jsonl");

            Directory.CreateDirectory(path);
            var failed = history.Read(repo);

            Assert.Empty(failed.Records);
            Assert.False(string.IsNullOrWhiteSpace(failed.ReadError));
        }
    }

    /// <summary>
    /// Statistics aggregate 30 local days of history, timing bands, most-broken rules, and never-fired rules.
    /// </summary>
    [Fact]
    public void StatisticsUseThirtyLocalDaysAndCurrentRules()
    {
        using(var temp = new TestFolder())
        {
            var report = Assert.IsType<StatsReport>(Service(temp.Path, false).Read(temp.Path));

            Assert.Equal(30, report.Days.Count);
            Assert.Equal(new DateOnly(2026, 10, 25), report.Oldest);
            Assert.Equal(new StatsDay(new DateOnly(2026, 11, 24), 1, 1, 2), report.Days[report.Days.Count - 1]);
            Assert.Equal(new StatsDay(new DateOnly(2026, 11, 23), 0, 0, 1), report.Days[report.Days.Count - 2]);
            Assert.Equal(new StatsDay(new DateOnly(2026, 11, 24), 1, 1, 3), report.Totals);
            Assert.Equal(12000, report.Timing.TypicalMilliseconds);
            Assert.NotNull(report.Timing.Slowest);
            Assert.Equal(48000, report.Timing.Slowest.Milliseconds);
            Assert.Equal(4, report.Timing.Slowest.FilesReviewed);
            Assert.Equal(_expectedBandCounts, BandCounts(report.Timing.Bands));
            Assert.Equal("1 of them quick review", report.Timing.Bands[0].Note);
            Assert.Empty(report.Timing.Bands[1].Note);
            Assert.Equal(2, report.UnreadableLines);
            Assert.Equal(_expectedMostBroken, RuleHitCounts(report.MostBroken));
            Assert.NotNull(report.MostBroken[0].Rule);
            Assert.Equal(Severity.Block, report.MostBroken[0].Rule.Effect);
            Assert.Null(report.MostBroken[1].Rule);
            Assert.Equal(new StatsRule("ALLOW001", "An exemption needs a reason", false, Severity.Block), report.MostBroken[2].Rule);
            Assert.Equal(new StatsRule("ARCH001", "A use breaks a direction", false, Severity.Block), report.MostBroken[3].Rule);
            Assert.Equal(5, report.RulesInForce);
            Assert.Equal(_expectedNeverFired, RuleIds(report.NeverFired));
        }
    }

    /// <summary>
    /// The <c>stats</c> command prints summary tables, notices for read errors, empty-state guidance, and <c>--all</c> expansion.
    /// </summary>
    /// <param name="empty">Whether the history contains no records.</param>
    /// <param name="showAll">Whether <c>--all</c> is passed to include all never-fired rules.</param>
    /// <param name="readError">Optional history read error message to simulate.</param>
    [Theory]
    [InlineData(false, false, null)]
    [InlineData(false, true, null)]
    [InlineData(true, false, null)]
    [InlineData(false, false, "Read interrupted.")]
    [InlineData(true, false, "Access denied")]
    public void StatsPrintsTheSharedFactsAndTheEmptyState(bool empty, bool showAll, string readError)
    {
        using(var temp = new TestFolder())
        {
            using(var output = new StringWriter())
            {
                using(var error = new StringWriter())
                {
                    var environment = new CommandEnvironment
                    {
                        CurrentFolder = temp.Path,
                        ProgramFolder = "/program",
                        ProgramPath = "/program/commitfence",
                        Input = TextReader.Null,
                        Output = output,
                        Error = error,
                        ShowTrace = false
                    };
                    var runner = new CommandRunner(new CommitFenceServices { Stats = Service(temp.Path, empty, readError) }, environment);
                    var code = runner.Run(showAll ? _statsAllArguments : _statsArguments);

                    Assert.Equal(ExitCode.Passed, code);
                    Assert.Empty(error.ToString());
                    var text = output.ToString().ReplaceLineEndings("\n");

                    if(readError != null)
                    {
                        var notice = empty ? "The history of reviews could not be read (access denied)." :
                            "The history of reviews could not be read in full (read interrupted), so the numbers below may leave reviews out.";

                        Assert.StartsWith(notice + "\n", text, StringComparison.Ordinal);
                    }

                    if(empty)
                    {
                        if(readError == null)
                        {
                            Assert.Equal(StatsReport.EmptyHeading + "\n" + StatsReport.EmptySentence + "\n", text);
                        }
                        else
                        {
                            Assert.DoesNotContain(StatsReport.EmptyHeading, text, StringComparison.Ordinal);
                        }

                        return;
                    }

                    Assert.Contains("5 reviews in 30 days\nFrom the hook: 5 reviews, 1 blocked.\n1 blocked, 1 incomplete, 3 allowed\n12 s typical, 48 s slowest", text, StringComparison.Ordinal);
                    Assert.Contains("Today, 24 Nov: 4 reviews, 1 blocked, 1 incomplete, 2 allowed", text, StringComparison.Ordinal);
                    Assert.Contains("Most broken\n4 rules had findings", text, StringComparison.Ordinal);
                    Assert.Contains("REMOVED01: 2", text, StringComparison.Ordinal);
                    Assert.Contains("ALLOW001 An exemption needs a reason (Blocks): 1", text, StringComparison.Ordinal);
                    Assert.Contains("ARCH001 A use breaks a direction (Blocks): 1", text, StringComparison.Ordinal);
                    Assert.Contains("4 of the 5 rules in force found nothing in 30 days.", text, StringComparison.Ordinal);
                    Assert.Contains("  IDE0005 ", text, StringComparison.Ordinal);
                    if(showAll)
                    {
                        Assert.Contains("  IDE0055 ", text, StringComparison.Ordinal);
                        Assert.DoesNotContain("more: commitfence stats --all", text, StringComparison.Ordinal);
                    }
                    else
                    {
                        Assert.DoesNotContain("  IDE0055 ", text, StringComparison.Ordinal);
                        Assert.Contains("and 1 more: commitfence stats --all", text, StringComparison.Ordinal);
                    }

                    Assert.Contains("Over 20 s: 1 - The slowest: 48 s, Tue 24 Nov, 00:30, 4 files", text, StringComparison.Ordinal);
                }
            }
        }
    }

    private static string PrefixForState(string state, string complete)
    {
        if(string.CompareOrdinal(state, "complete") == 0)
            return complete;

        if(string.CompareOrdinal(state, "torn") == 0)
            return complete.AsSpan().Slice(0, complete.Length - 2).ToString();

        if(string.CompareOrdinal(state, "unknown") == 0)
            return complete.Replace("\"format\":1", "\"format\":9", StringComparison.Ordinal);

        if(string.CompareOrdinal(state, "missing fields") == 0)
            return /*lang=json,strict*/ "{\"format\":1}";

        return string.Empty;
    }

    private static List<int> BandCounts(IReadOnlyList<StatsTimeBand> bands)
    {
        var counts = new List<int>(bands.Count);

        foreach(var band in bands)
        {
            counts.Add(band.Count);
        }

        return counts;
    }

    private static List<ExpectedRuleHitCount> RuleHitCounts(IReadOnlyList<StatsFindingCount> rows)
    {
        var counts = new List<ExpectedRuleHitCount>(rows.Count);

        foreach(var row in rows)
        {
            counts.Add(new ExpectedRuleHitCount(row.Id, row.Count));
        }

        return counts;
    }

    private static List<string> RuleIds(IReadOnlyList<StatsRule> rules)
    {
        var ids = new List<string>(rules.Count);

        foreach(var rule in rules)
        {
            ids.Add(rule.Id);
        }

        return ids;
    }

    private static StatsService Service(string folder, bool empty, string readError = null)
    {
        File.WriteAllText(Path.Combine(folder, Settings), ReviewSources.Settings(ReviewSources.Team010, RulesFixture.MethodRule));
        File.WriteAllText(Path.Combine(folder, ".editorconfig"), "root = true\n\n[*.cs]\n" +
            "dotnet_diagnostic.IDE0055.severity = warning\ndotnet_diagnostic.CA1822.severity = warning\ndotnet_diagnostic.IDE0005.severity = warning\n");
        var files = new SystemFileSystem();
        var data = new FixedDataFolder(Path.Combine(folder, "data"));
        var languages = new List<ILanguage> { new CSharpLanguage(new ProcessRunner(), files) };
        var memory = new MemoryHistory { ReadError = readError };

        if(!empty)
        {
            memory.Records.AddRange(new ReviewRecord[]
            {
                FullEntry(_today.AddDays(-30), RecordedReviewOutcome.Blocked, 60000, new RecordedRuleCount("TEAM011", 99)),
                FullEntry(_today.AddHours(-1), RecordedReviewOutcome.Warned, 8000, new RecordedRuleCount("TEAM010", 2)),
                FullEntry(_today, RecordedReviewOutcome.Blocked, 48000, new RecordedRuleCount("TEAM010", 3),
                    new RecordedRuleCount("ALLOW001", 1), new RecordedRuleCount("ARCH001", 1)),
                FullEntry(_today, RecordedReviewOutcome.Incomplete, 12000, new RecordedRuleCount("REMOVED01", 2)),
                QuickEntry(_today, RecordedReviewOutcome.Clean, 9000),
                QuickEntry(_today, RecordedReviewOutcome.Clean, 3000)
            });
            memory.Unreadable = 2;
        }

        return new StatsService(new FakeGit(folder), new FixedClock(_today), memory, new RuleService(files, new FileSettingsLock(data), languages, new ICodeAnalysis[] { new CSharpCodeAnalysis() }));
    }

    private static ReviewScope PreparePush(ReviewHarness harness, bool blocked)
    {
        var settings = ReviewSources.Settings(ReviewSources.Team010);
        var before = ReviewSources.Class("Core", "public int Value() => 4;");
        var implementation = blocked ? "public int Value(int x)\n{\n    if(x > 0)\n    {\n        return 1;\n    }\n    return 0;\n}" : "public int Value() => 5;";
        var after = ReviewSources.Class("Core", implementation);

        harness.Fake.AddCommit("before", new Dictionary<string, string>(StringComparer.Ordinal) { [Settings] = settings, [FilePath] = before });
        harness.Fake.AddCommit("after", new Dictionary<string, string>(StringComparer.Ordinal) { [Settings] = settings, [FilePath] = after }, "before");
        harness.Fake.Name("HEAD", "after");
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, Settings), settings);
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, FilePath), after);
        var pushed = new PushedRef("refs/heads/main", FakeGit.IdOf("after"), "refs/heads/main", FakeGit.IdOf("before"));

        return ReviewScope.ForPush("origin", "https://example.invalid/origin", PushedRefs.FromRefs(new PushedRef[] { pushed }));
    }

    private static ReviewRecord FullEntry(DateTimeOffset time, RecordedReviewOutcome outcome, long duration, params RecordedRuleCount[] findings)
    {
        return new ReviewRecord
        {
            Format = ReviewRecord.CurrentFormat,
            EndedAt = time.ToUniversalTime(),
            Source = ReviewSource.Hook,
            Outcome = outcome,
            DurationMilliseconds = duration,
            Full = true,
            FilesReviewed = 4,
            Findings = findings
        };
    }

    private static ReviewRecord QuickEntry(DateTimeOffset time, RecordedReviewOutcome outcome, long duration)
    {
        return new ReviewRecord
        {
            Format = ReviewRecord.CurrentFormat,
            EndedAt = time.ToUniversalTime(),
            Source = ReviewSource.Hook,
            Outcome = outcome,
            DurationMilliseconds = duration,
            Full = false,
            FilesReviewed = 4,
            Findings = Array.Empty<RecordedRuleCount>()
        };
    }

    private static string Print(ReviewResult result)
    {
        using(var writer = new StringWriter())
        {
            new PlainTextReporter(writer, countByRule: false).Write(result);
            return writer.ToString();
        }
    }
}