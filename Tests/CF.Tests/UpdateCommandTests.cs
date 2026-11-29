using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CF.Adapters.Updates;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Review;
using CF.Core.Updates;
using Xunit;

namespace CF.Tests;

/// <summary>
/// "commitfence update" and "commitfence update --check", the one line that says a newer version exists (where it shows, once a day,
/// and the places it never does), and the whole update against a feed in a folder.
/// </summary>
public sealed class UpdateCommandTests
{
    private static readonly DateTimeOffset _now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] _checkArgs = new string[] { "update", "--check" };
    private static readonly string[] _updateArgs = new string[] { "update" };
    private static readonly string[] _unknownOptionArgs = new string[] { "update", "--now" };
    private static readonly string[] _hookArgs = new string[] { "review", "--hook", "pre-push", "origin", "https://example.com/r.git" };
    private static readonly string[] _catalogArgs = new string[] { "catalog" };
    private static readonly string[] _versionArgs = new string[] { "--version" };

    private readonly StringWriter _output = new StringWriter();
    private readonly StringWriter _error = new StringWriter();
    private readonly FakeUpdater _updater = new FakeUpdater();
    private readonly MemoryCheckRecord _record = new MemoryCheckRecord();
    private readonly FixedClock _clock = new FixedClock(_now);

    /// <summary>
    /// Update CLI handles <c>--check</c>, actual updates, failures, non-release copies, and unknown options.
    /// </summary>
    /// <param name="row">The command scenario under test.</param>
    [Theory]
    [InlineData("check, newer version")]
    [InlineData("check, up to date")]
    [InlineData("check, cannot be answered")]
    [InlineData("update, up to date")]
    [InlineData("update, fails")]
    [InlineData("update, copy cannot update itself")]
    [InlineData("update, unknown option")]
    public void CommandHonorsCheckOnlyAndInstallOutcome(string row)
    {
        var args = row.StartsWith("check", StringComparison.Ordinal) ? _checkArgs : _updateArgs;

        if(NeedsAvailableRelease(row))
        {
            _updater.Result = FakeUpdater.Available("9.0.0.0");
        }
        else if(string.CompareOrdinal(row, "check, cannot be answered") == 0)
        {
            _updater.Result = new UpdateCheckResult { Status = UpdateCheckStatus.Failed, Problem = "GitHub could not be reached (No such host is known.)." };
        }
        else if(string.CompareOrdinal(row, "update, unknown option") == 0)
        {
            args = _unknownOptionArgs;
        }

        if(string.CompareOrdinal(row, "update, fails") == 0)
        {
            _updater.InstallFailure = new UpdateException("The download of version 9.0.0.0 is damaged. Nothing was changed.");
        }
        else if(string.CompareOrdinal(row, "update, copy cannot update itself") == 0)
        {
            _updater.Problem = "This copy is not a release download, so it cannot update itself.";
        }

        var exitCode = CreateRunner().Run(args);

        // a check never installs; nothing installs unless there is something newer and this copy can take it
        Assert.Equal(string.CompareOrdinal(row, "update, fails") == 0 ? 1 : 0, _updater.Installs);
        AssertCommandOutcome(row, exitCode);
    }

    /// <summary>
    /// Passive update notice runs at most once per day on interactive terminals and stays silent in hooks, pipes, CI, and update commands.
    /// </summary>
    /// <param name="context">The execution context name under test.</param>
    [Theory]
    [InlineData("a hook")]
    [InlineData("output that is not a terminal")]
    [InlineData("a pipeline")]
    [InlineData("the update command")]
    [InlineData("a terminal")]
    public void PassiveNoticeObservesTerminalAndSchedule(string context)
    {
        _updater.Result = FakeUpdater.Available("9.0.0.0");

        if(string.CompareOrdinal(context, "a terminal") != 0)
        {
            // the places the program never asks the network in: a hook, a pipe or file, CI, and the command that asks by itself
            var args = ContextArguments(context);

            CreateNotice(isTerminal: string.CompareOrdinal(context, "output that is not a terminal") != 0, inCi: string.CompareOrdinal(context, "a pipeline") == 0).ShowIfDue(args);

            Assert.Equal(0, _updater.Checks);
            Assert.Equal(string.Empty, _error.ToString());
            Assert.Equal(string.Empty, _output.ToString());
            Assert.Null(_record.LastCheckUtc);
            return;
        }

        var notice = CreateNotice();

        notice.ShowIfDue(_catalogArgs);

        // at a terminal a newer release is one line on the error stream, after the command's own output
        Assert.Contains("9.0.0.0 is available", _error.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, _output.ToString());
        Assert.Equal(_now.UtcDateTime, _record.LastCheckUtc);

        // the same day nothing more is said and nothing more is asked; the next day it is asked again
        notice.ShowIfDue(_catalogArgs);
        Assert.Equal(1, _updater.Checks);
        Assert.Single(SplitNonEmptyLines(_error.ToString()));
        _clock.Now = _now.AddHours(25);
        notice.ShowIfDue(_versionArgs);
        Assert.Equal(2, _updater.Checks);
        Assert.Equal(2, SplitNonEmptyLines(_error.ToString()).Count);

        // a check that fails is silent, and still counts as the day's check: offline, it is not asked again at every command
        var quiet = new StringWriter();
        var failing = new FakeUpdater { Result = new UpdateCheckResult { Status = UpdateCheckStatus.Failed, Problem = "GitHub answered 403 (Forbidden)." } };
        var failingRecord = new MemoryCheckRecord();
        var failingNotice = new UpdateNotice(failing, failingRecord, _clock, new CommandEnvironment
        {
            CurrentFolder = "/work",
            ProgramFolder = "/program",
            ProgramPath = "/program/commitfence",
            Input = TextReader.Null,
            Output = _output,
            Error = quiet,
            ShowTrace = false,
            IsTerminal = true,
            InContinuousIntegration = false
        });

        failingNotice.ShowIfDue(_catalogArgs);
        failingNotice.ShowIfDue(_catalogArgs);
        Assert.Equal(string.Empty, quiet.ToString());
        Assert.Equal(_clock.Now.UtcDateTime, failingRecord.LastCheckUtc);
        Assert.Equal(1, failing.Checks);

        // a check is due when nothing was recorded, and after a day or when the clock went back
        var due = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);

        Assert.True(UpdateSchedule.IsCheckDue(null, due));
        Assert.False(UpdateSchedule.IsCheckDue(due.AddHours(-23), due));
        Assert.True(UpdateSchedule.IsCheckDue(due.AddHours(-24), due));
        Assert.True(UpdateSchedule.IsCheckDue(due.AddHours(5), due));
    }

    /// <summary>
    /// Persisted update check timestamps are stored per program name and tolerate corrupted files.
    /// </summary>
    [Fact]
    public void ReminderRecordSurvivesRestartPerProgram()
    {
        using(var folder = new TestFolder())
        {
            var dataFolder = new FixedDataFolder(folder.Path);

            Assert.Null(new FileUpdateCheckRecord(dataFolder, "commitfence").LastCheckUtc);

            new FileUpdateCheckRecord(dataFolder, "commitfence").Save(_now.UtcDateTime);

            // a new record, as after a restart, reads the time back; the other program has its own
            Assert.Equal(_now.UtcDateTime, new FileUpdateCheckRecord(dataFolder, "commitfence").LastCheckUtc);
            Assert.Null(new FileUpdateCheckRecord(dataFolder, "commitfenceapp").LastCheckUtc);

            // a record that cannot be read is no record: the check may be made
            File.WriteAllText(Path.Combine(folder.Path, "update-check-commitfence"), "not a time");
            Assert.Null(new FileUpdateCheckRecord(dataFolder, "commitfence").LastCheckUtc);
        }
    }

    /// <summary>
    /// Signed zip and tar.gz release packages replace owned files while leaving unrelated user files intact.
    /// </summary>
    /// <param name="fullDownload"><c>true</c> for the desktop app package; <c>false</c> for the CLI package.</param>
    /// <param name="packageName">The release package archive file name.</param>
    [Theory]
    [InlineData(true, "CommitFence-test.zip")]
    [InlineData(false, "commitfence-cli-test.tar.gz")]
    public async Task SignedPackageUpdatesOnlyOwnedFiles(bool fullDownload, string packageName)
    {
        var kind = fullDownload ? PackageKind.App : PackageKind.CommandLine;

        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), kind);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));

            ReleaseFixtures.PublishPackage(feed, packageName, kind, null);
            var runner = CreateRunner(new FeedUpdater(feed, packageName, install));
            var before = ReleaseFixtures.Snapshot(install.Folder);
            var checkWork = new RunnerWork(runner, _checkArgs);
            var updateWork = new RunnerWork(runner, _updateArgs);

            // --check asks the feed for its latest release and changes nothing
            Assert.Equal(ExitCode.Passed, await Task.Run(checkWork.Run));
            Assert.Contains("9.0.0.0", _output.ToString(), StringComparison.Ordinal);
            Assert.Equal(before, ReleaseFixtures.Snapshot(install.Folder));
            Assert.Single(feed.Requests);

            Assert.Equal(ExitCode.Passed, await Task.Run(updateWork.Run));

            Assert.Contains("is now version 9.0.0.0", _output.ToString(), StringComparison.Ordinal);
            Assert.Equal("new cli", File.ReadAllText(Path.Combine(install.Folder, ReleaseFixtures.Program("commitfence"))));
            Assert.Equal("new analyzer", File.ReadAllText(Path.Combine(install.Folder, "analyzers", "CF.Meaning.dll")));
            Assert.Equal("new license", File.ReadAllText(Path.Combine(install.Folder, "LICENSE")));
            Assert.True(File.Exists(Path.Combine(install.Folder, "licenses", "New.txt")));
            Assert.False(File.Exists(Path.Combine(install.Folder, "licenses", "Old.txt")));

            // what is not the program's is left alone, and the app is there only for the download that has it
            Assert.Equal("mine", File.ReadAllText(Path.Combine(install.Folder, "notes.txt")));
            var appPath = Path.Combine(install.Folder, ReleaseFixtures.Program("commitfenceapp"));

            if(kind == PackageKind.App)
            {
                Assert.Equal("new app", File.ReadAllText(appPath));
            }
            else
            {
                Assert.False(File.Exists(appPath));
            }

            // the download folder is gone, and the old files are what the next start deletes
            Assert.False(Directory.Exists(Path.Combine(install.Folder, UpdateInstaller.StagingFolderName)));
            Assert.True(UpdateInstaller.TryCleanUp(install.Folder));
            foreach(var name in ReleaseFixtures.ListFolder(install.Folder))
            {
                Assert.False(name.EndsWith(UpdateInstaller.OldSuffix, StringComparison.Ordinal));
            }
        }
    }

    /// <summary>
    /// Tampered packages, untrusted keys, missing signatures, lost streams, and missing executables fail without modifying the install.
    /// </summary>
    /// <param name="row">The invalid release scenario under test.</param>
    /// <param name="said">The expected substring in the error output.</param>
    [Theory]
    [InlineData("a package changed after it was signed", "damaged")]
    [InlineData("another key signed it", "not signed by CommitFence")]
    [InlineData("the checksums changed after they were signed", "not signed by CommitFence")]
    [InlineData("there is no signature", "not signed by CommitFence")]
    [InlineData("the connection is lost", "The download failed")]
    [InlineData("the package has no program", "Renamed.exe")]
    public async Task InvalidReleaseCannotChangeInstallation(string row, string said)
    {
        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.App);
            var packageName = "CommitFence-test.zip";
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));
            var release = ReleaseFixtures.PublishPackage(feed, packageName, PackageKind.App, null);
            var packageAddress = release.PackageUri == null ? null : release.PackageUri.ToString();
            string trustedKey = null;

            if(string.CompareOrdinal(row, "a package changed after it was signed") == 0)
            {
                var bytes = feed.Read(packageName);

                bytes[bytes.Length / 2] ^= 0xFF;
                feed.Write(packageName, bytes);
            }
            else if(string.CompareOrdinal(row, "another key signed it") == 0)
            {
                using(var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256))
                {
                    trustedKey = otherKey.ExportSubjectPublicKeyInfoPem();
                }
            }
            else if(string.CompareOrdinal(row, "the checksums changed after they were signed") == 0)
            {
                feed.Write("SHA256SUMS.txt", Encoding.UTF8.GetString(feed.Read("SHA256SUMS.txt")).Replace("cccc", "dddd", StringComparison.Ordinal));
            }
            else if(string.CompareOrdinal(row, "there is no signature") == 0)
            {
                feed.Write("SHA256SUMS.txt.sig", Array.Empty<byte>());
            }
            else if(string.CompareOrdinal(row, "the connection is lost") == 0)
            {
                feed.DropWhileReading = packageAddress;
            }
            else
            {
                install = new InstallLocation { Folder = install.Folder, Executable = Path.Combine(install.Folder, "Renamed.exe"), Kind = PackageKind.App };
            }

            var before = ReleaseFixtures.Snapshot(install.Folder);
            var runner = CreateRunner(new FeedUpdater(feed, packageName, install, trustedKey));
            var updateWork = new RunnerWork(runner, _updateArgs);
            var exitCode = await Task.Run(updateWork.Run);

            Assert.Equal(ExitCode.Blocked, exitCode);
            Assert.Contains(said, _error.ToString(), StringComparison.Ordinal);
            Assert.Contains("Nothing was changed", _error.ToString(), StringComparison.Ordinal);
            Assert.Equal(before, ReleaseFixtures.Snapshot(install.Folder));

            // a release that is not signed by the key is refused before its package is fetched at all
            if(string.CompareOrdinal(said, "not signed by CommitFence") == 0)
                Assert.DoesNotContain(packageAddress, feed.Requests);
        }
    }

    private static bool NeedsAvailableRelease(string row)
    {
        if(string.CompareOrdinal(row, "check, newer version") == 0)
            return true;

        if(string.CompareOrdinal(row, "update, fails") == 0)
            return true;

        return string.CompareOrdinal(row, "update, copy cannot update itself") == 0;
    }

    private void AssertCommandOutcome(string row, ExitCode exitCode)
    {
        if(string.CompareOrdinal(row, "check, newer version") == 0)
        {
            Assert.Equal(ExitCode.Passed, exitCode);
            Assert.Contains("9.0.0.0", _output.ToString(), StringComparison.Ordinal);
            Assert.Contains("commitfence update", _output.ToString(), StringComparison.Ordinal);
            Assert.Equal(string.Empty, _error.ToString());
            return;
        }

        if(string.CompareOrdinal(row, "check, up to date") == 0 || string.CompareOrdinal(row, "update, up to date") == 0)
        {
            Assert.Equal(ExitCode.Passed, exitCode);
            Assert.Contains("up to date", _output.ToString(), StringComparison.Ordinal);
            return;
        }

        if(string.CompareOrdinal(row, "check, cannot be answered") == 0)
        {
            Assert.Equal(ExitCode.Blocked, exitCode);
            Assert.Contains("GitHub could not be reached", _error.ToString(), StringComparison.Ordinal);
            Assert.Equal(string.Empty, _output.ToString());
            return;
        }

        if(string.CompareOrdinal(row, "update, fails") == 0)
        {
            Assert.Equal(ExitCode.Blocked, exitCode);
            Assert.Contains("is damaged. Nothing was changed.", _error.ToString(), StringComparison.Ordinal);
            return;
        }

        if(string.CompareOrdinal(row, "update, copy cannot update itself") == 0)
        {
            Assert.Equal(ExitCode.Blocked, exitCode);
            Assert.Contains("not a release download", _error.ToString(), StringComparison.Ordinal);
            Assert.Contains("releases/tag/v9.0.0.0", _error.ToString(), StringComparison.Ordinal);
            return;
        }

        Assert.Equal(ExitCode.BadSettingsOrUsage, exitCode);
        Assert.Equal(0, _updater.Checks);
        Assert.Contains("commitfence update [--check]", _error.ToString(), StringComparison.Ordinal);
    }

    private static string[] ContextArguments(string context)
    {
        if(string.CompareOrdinal(context, "a hook") == 0)
            return _hookArgs;

        if(string.CompareOrdinal(context, "the update command") == 0)
            return _checkArgs;

        return _catalogArgs;
    }

    private static List<string> SplitNonEmptyLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();
        var newline = Environment.NewLine.AsSpan();

        while(remaining.Length > 0)
        {
            var index = remaining.IndexOf(newline);

            if(index < 0)
            {
                if(remaining.Length > 0)
                    lines.Add(remaining.ToString());

                return lines;
            }

            if(index > 0)
                lines.Add(remaining.Slice(0, index).ToString());

            remaining = remaining.Slice(index + newline.Length);
        }

        return lines;
    }

    private CommandEnvironment CreateEnvironment(bool isTerminal = true, bool inCi = false)
    {
        return new CommandEnvironment
        {
            CurrentFolder = "/work",
            ProgramFolder = "/program",
            ProgramPath = "/program/commitfence",
            Input = TextReader.Null,
            Output = _output,
            Error = _error,
            ShowTrace = false,
            IsTerminal = isTerminal,
            InContinuousIntegration = inCi
        };
    }

    private CommandRunner CreateRunner()
    {
        return CreateRunner(_updater);
    }

    private CommandRunner CreateRunner(Core.Ports.IUpdater updater)
    {
        return new CommandRunner(new CommitFenceServices { Updater = updater }, CreateEnvironment());
    }

    private UpdateNotice CreateNotice(bool isTerminal = true, bool inCi = false)
    {
        return new UpdateNotice(_updater, _record, _clock, CreateEnvironment(isTerminal, inCi));
    }
}