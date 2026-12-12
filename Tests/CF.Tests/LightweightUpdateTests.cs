using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CF.Adapters.Updates;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Review;
using CF.Tests.Wire;
using Xunit;

namespace CF.Tests;

/// <summary>
/// The lightweight Linux command line, which uses the .NET runtime installed on the machine: it is updated from its own
/// download, never from the standalone one, and the standalone command line and the app keep theirs. The updater is the
/// real one, over a feed in a folder.
/// </summary>
public sealed class LightweightUpdateTests
{
    private static string LightweightPackage { get; } = "commitfence-cli-linux-x64-lightweight.tar.gz";
    private static string StandalonePackage { get; } = "commitfence-cli-linux-x64.tar.gz";

    private static readonly string[] _updateArgs = new string[] { "update" };

    private readonly StringWriter _output = new StringWriter();
    private readonly StringWriter _error = new StringWriter();

    /// <summary>
    /// A lightweight copy installs the signed lightweight download even when the standalone one is in the same release,
    /// and never fetches the standalone one.
    /// </summary>
    [Fact]
    public async Task LightweightCopyInstallsLightweightDownload()
    {
        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.CommandLine);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));

            ReleaseFixtures.PublishPackage(feed, LightweightPackage, PackageKind.CommandLine, null);
            WriteRelease(feed, LightweightPackage, StandalonePackage);
            var updateWork = new RunnerWork(CreateRunner(CreateUpdater(feed, install, "linux-x64")), _updateArgs);

            var exitCode = await Task.Run(updateWork.Run);

            Assert.Equal(ExitCode.Passed, exitCode);
            Assert.Contains("is now version 9.0.0.0", _output.ToString(), StringComparison.Ordinal);
            Assert.Equal("new cli", File.ReadAllText(Path.Combine(install.Folder, ReleaseFixtures.Program("commitfence"))));
            Assert.Contains(LocalFeed.Address + LightweightPackage, feed.Requests);
            Assert.DoesNotContain(LocalFeed.Address + StandalonePackage, feed.Requests);
        }
    }

    /// <summary>
    /// A release without the lightweight download leaves a lightweight copy as it is, names the missing download, and does
    /// not fetch the standalone one in its place.
    /// </summary>
    [Fact]
    public async Task LightweightCopyRefusesReleaseWithoutLightweightDownload()
    {
        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.CommandLine);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));

            ReleaseFixtures.PublishPackage(feed, StandalonePackage, PackageKind.CommandLine, null);
            var before = ReleaseFixtures.Snapshot(install.Folder);
            var updateWork = new RunnerWork(CreateRunner(CreateUpdater(feed, install, "linux-x64")), _updateArgs);

            var exitCode = await Task.Run(updateWork.Run);

            Assert.Equal(UpdateCommand.CouldNot, exitCode);
            Assert.Contains("Version 9.0.0.0 has no commitfence-cli-linux-x64-lightweight.tar.gz, the lightweight download this copy is updated from.", _error.ToString(), StringComparison.Ordinal);
            Assert.Equal(before, ReleaseFixtures.Snapshot(install.Folder));
            Assert.DoesNotContain(LocalFeed.Address + StandalonePackage, feed.Requests);
        }
    }

    /// <summary>
    /// The lightweight build takes its own download only where the command line is on its own; the standalone command
    /// line and a folder with the app take the system's download, and a lightweight build for a system without a
    /// lightweight download has none at all.
    /// </summary>
    /// <param name="lightweightRuntime">The runtime the lightweight build names; null for every other build.</param>
    /// <param name="app"><c>true</c> when the folder holds the app.</param>
    /// <param name="lightweightDownload"><c>true</c> when the lightweight download is expected; <c>false</c> for the system's download.</param>
    [Theory]
    [InlineData("linux-x64", false, true)]
    [InlineData("linux-x64", true, false)]
    [InlineData(null, false, false)]
    [InlineData(null, true, false)]
    public async Task EditionAndFolderChooseDownload(string lightweightRuntime, bool app, bool lightweightDownload)
    {
        using(var folder = new TestFolder())
        {
            var kind = app ? PackageKind.App : PackageKind.CommandLine;
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), kind);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));

            WriteRelease(feed, LightweightPackage, StandalonePackage);

            var result = await CreateUpdater(feed, install, lightweightRuntime).CheckAsync(CancellationToken.None);

            var expected = lightweightDownload ? LightweightPackage : UpdateChecker.GetPackageName(RuntimeInformation.RuntimeIdentifier, kind);

            Assert.Equal(expected, result.Release.PackageName);
            if(!lightweightDownload)
                Assert.NotEqual(LightweightPackage, result.Release.PackageName);
        }
    }

    /// <summary>
    /// A lightweight build for a system that has no lightweight download asks for none, and is not offered the standalone
    /// download either.
    /// </summary>
    [Fact]
    public async Task LightweightBuildForOtherSystemHasNoDownload()
    {
        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.CommandLine);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));

            WriteRelease(feed, LightweightPackage, StandalonePackage);
            var updater = CreateUpdater(feed, install, "linux-arm64");

            var result = await updater.CheckAsync(CancellationToken.None);

            Assert.Null(result.Release.PackageName);
            Assert.Null(result.Release.PackageUri);
            Assert.Equal("Version 9.0.0.0 has no download the program can install by itself on this system.", updater.FindProblem(result.Release));
        }
    }

    /// <summary>
    /// The runtimeconfig value marks the lightweight build only when it names a runtime, and the test host, built like
    /// every other build, has none.
    /// </summary>
    [Fact]
    public void RuntimeconfigValueMarksLightweightBuild()
    {
        Assert.Equal("linux-x64", LightweightEdition.ReadRuntime("linux-x64"));
        Assert.Equal("linux-x64", LightweightEdition.ReadRuntime(" linux-x64 "));
        Assert.Null(LightweightEdition.ReadRuntime(null));
        Assert.Null(LightweightEdition.ReadRuntime(string.Empty));
        Assert.Null(LightweightEdition.ReadRuntime("  "));
        Assert.Null(LightweightEdition.ReadRuntime(true));

        Assert.Null(LightweightEdition.FindRuntime());
    }

    private static ReleaseUpdater CreateUpdater(LocalFeed feed, InstallLocation install, string lightweightRuntime)
    {
        return new ReleaseUpdater(new ReleaseUpdaterParts
        {
            Http = feed.CreateClient(),
            Feed = LocalFeed.FeedUri,
            CurrentVersion = new Version(1, 0, 0, 0),
            Location = install,
            TrustedKey = TestSigning.PublicKey,
            LightweightRuntime = lightweightRuntime
        });
    }

    /// <summary>
    /// Writes the latest release with both command-line downloads listed, whether or not the feed holds them.
    /// </summary>
    private static void WriteRelease(LocalFeed feed, string firstPackage, string secondPackage)
    {
        var assets = new List<ReleaseAssetWire>
        {
            new ReleaseAssetWire(firstPackage, LocalFeed.Address + firstPackage),
            new ReleaseAssetWire(secondPackage, LocalFeed.Address + secondPackage),
            new ReleaseAssetWire("SHA256SUMS.txt", LocalFeed.Address + "SHA256SUMS.txt"),
            new ReleaseAssetWire("SHA256SUMS.txt.sig", LocalFeed.Address + "SHA256SUMS.txt.sig")
        };
        var release = new ReleaseWire(ReleaseFixtures.NewVersionTag, "https://github.com/TheSharpFactory/CommitFence/releases/tag/v9.0.0.0", "Better things.", assets);

        feed.Write("latest.json", JsonSerializer.Serialize(release, WireJsonContext.Default.ReleaseWire));
    }

    private CommandRunner CreateRunner(ReleaseUpdater updater)
    {
        return new CommandRunner(new CommitFenceServices { Updater = updater }, CreateEnvironment());
    }

    private CommandEnvironment CreateEnvironment()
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
            IsTerminal = true,
            InContinuousIntegration = false
        };
    }
}