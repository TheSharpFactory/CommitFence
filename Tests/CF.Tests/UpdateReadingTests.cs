using System;
using System.Net;
using System.Threading.Tasks;
using CF.Adapters.Updates;
using CF.Core.Updates;
using Xunit;

namespace CF.Tests;

/// <summary>
/// Reading the release feed: which release is offered and whether the program may install it, which download each system takes, and
/// what a feed that does not answer looks like. No test touches the network: a feed in a temporary folder answers.
/// </summary>
public sealed class UpdateReadingTests
{
    private static string Package { get; } = "CommitFence-win-x64.zip";

    private static readonly ReleaseSelectionCase[] _releaseSelectionCases = new ReleaseSelectionCase[]
    {
        new ReleaseSelectionCase { Why = "a newer release", Tag = "v9.0.0.0", Running = "1.2.0.3", WithChecksums = true, WithSignature = true, Status = "Available", Installable = true },
        new ReleaseSelectionCase { Why = "versions are numbers, not text", Tag = "v1.0.10.0", Running = "1.0.9.0", WithChecksums = true, WithSignature = true, Status = "Available", Installable = true },
        new ReleaseSelectionCase { Why = "the same release", Tag = "v1.2.0.3", Running = "1.2.0.3", WithChecksums = true, WithSignature = true, Status = "UpToDate", Installable = false },
        new ReleaseSelectionCase { Why = "an older release", Tag = "v1.1.8.8", Running = "1.2.0.3", WithChecksums = true, WithSignature = true, Status = "UpToDate", Installable = false },
        new ReleaseSelectionCase { Why = "an older release, as text it would be newer", Tag = "v1.0.9.0", Running = "1.0.10.0", WithChecksums = true, WithSignature = true, Status = "UpToDate", Installable = false },
        new ReleaseSelectionCase { Why = "no checksums", Tag = "v9.0.0.0", Running = "1.0", WithChecksums = false, WithSignature = true, Status = "Available", Installable = false },
        new ReleaseSelectionCase { Why = "no signature", Tag = "v9.0.0.0", Running = "1.0", WithChecksums = true, WithSignature = false, Status = "Available", Installable = false }
    };

    private static readonly FeedFailureCase[] _feedFailureCases = new FeedFailureCase[]
    {
        new FeedFailureCase { Why = "an error answer", Status = HttpStatusCode.Forbidden, NoNetwork = false, Dropped = false, Problem = "403" },
        new FeedFailureCase { Why = "no network", Status = HttpStatusCode.OK, NoNetwork = true, Dropped = false, Problem = "could not be reached" },
        new FeedFailureCase { Why = "the connection dropped while reading", Status = HttpStatusCode.OK, NoNetwork = false, Dropped = true, Problem = null }
    };

    /// <summary>
    /// The release feed case names checked by <see cref="ReleaseSelectionRequiresCompatibleTrustedAssets"/>.
    /// </summary>
    public static TheoryData<string> ReleaseSelectionCaseNames { get; } = CreateReleaseSelectionCaseNames();

    /// <summary>
    /// The feed failure case names checked by <see cref="FeedFailureReturnsUnavailable"/>.
    /// </summary>
    public static TheoryData<string> FeedFailureCaseNames { get; } = CreateFeedFailureCaseNames();

    /// <summary>
    /// Newer releases with matching HTTPS package, checksum, and signature assets are offered as installable; older, untrusted, or malformed feeds are rejected.
    /// </summary>
    /// <param name="caseName">The name of the release selection case to run.</param>
    [Theory]
    [MemberData(nameof(ReleaseSelectionCaseNames))]
    public void ReleaseSelectionRequiresCompatibleTrustedAssets(string caseName)
    {
        var testCase = FindReleaseSelectionCase(caseName);
        var json = ReleaseFixtures.ComposeReleaseJson(testCase.Tag, Package, testCase.WithChecksums);

        if(!testCase.WithSignature)
            json = json.Replace("SHA256SUMS.txt.sig", "notes.txt", StringComparison.Ordinal);

        var result = UpdateChecker.ReadRelease(json, Version.Parse(testCase.Running), Package);

        Assert.True(Enum.TryParse<UpdateCheckStatus>(testCase.Status, out var expected), testCase.Why);
        Assert.Equal(expected, result.Status);
        if(expected == UpdateCheckStatus.Available)
        {
            Assert.NotNull(result.Release);

            var pageUri = result.Release.PageUri == null ? null : result.Release.PageUri.ToString();

            Assert.Equal(testCase.Installable, result.Release.CanInstall);
            Assert.True(UpdateChecker.TryParseVersion(testCase.Tag, out var version));
            Assert.Equal(version, result.Release.Version);
            Assert.Equal(new Uri(LocalFeed.Address + Package), result.Release.PackageUri);
            Assert.Equal("https://github.com/TheSharpFactory/CommitFence/releases/tag/" + testCase.Tag, pageUri);
            Assert.Equal(testCase.WithChecksums, result.Release.ChecksumsUri != null);
            Assert.Equal(testCase.WithChecksums && testCase.WithSignature, result.Release.SignatureUri != null);
        }

        // a feed that is not one, a release of another kind of folder, and a download that is not https are not taken
        Assert.Equal(UpdateCheckStatus.Failed, UpdateChecker.ReadRelease(/*lang=json,strict*/ "{\"message\":\"Not Found\"}", new Version(1, 0), Package).Status);
        Assert.Equal(UpdateCheckStatus.Failed, UpdateChecker.ReadRelease("<html>", new Version(1, 0), Package).Status);
        Assert.Equal(UpdateCheckStatus.Failed, UpdateChecker.ReadRelease("[]", new Version(1, 0), Package).Status);

        var otherKind = UpdateChecker.ReadRelease(ReleaseFixtures.ComposeReleaseJson("v9.0.0.0", Package, true), new Version(1, 0), "commitfence-cli-win-x64.zip");

        Assert.NotNull(otherKind.Release);
        Assert.Null(otherKind.Release.PackageUri);
        Assert.False(otherKind.Release.CanInstall);

        var plain = ReleaseFixtures.ComposeReleaseJson("v9.0.0.0", Package, true).Replace(LocalFeed.Address, "http://example.com/x/", StringComparison.Ordinal);
        var insecure = UpdateChecker.ReadRelease(plain, new Version(1, 0), Package);
        var insecurePackage = insecure.Release == null ? null : insecure.Release.PackageUri;
        var insecureChecksums = insecure.Release == null ? null : insecure.Release.ChecksumsUri;
        var insecureSignature = insecure.Release == null ? null : insecure.Release.SignatureUri;

        Assert.Null(insecurePackage);
        Assert.Null(insecureChecksums);
        Assert.Null(insecureSignature);
        Assert.False(UpdateChecker.TryParseVersion("latest", out _));
        Assert.False(UpdateChecker.TryParseVersion(null, out _));
    }

    /// <summary>
    /// Each runtime identifier and package kind maps to its expected archive name, or <c>null</c> when unsupported.
    /// </summary>
    /// <param name="runtime">The .NET runtime identifier.</param>
    /// <param name="app"><c>true</c> for the desktop application package; <c>false</c> for the command-line tool package.</param>
    /// <param name="expected">The expected archive file name, or <c>null</c> when the platform is unsupported.</param>
    [Theory]
    [InlineData("win-x64", true, "CommitFence-win-x64.zip")]
    [InlineData("win-arm64", true, "CommitFence-win-arm64.zip")]
    [InlineData("osx-arm64", true, "CommitFence-osx-arm64.zip")]
    [InlineData("osx-x64", true, "CommitFence-osx-x64.zip")]
    [InlineData("linux-x64", true, "CommitFence-linux-x64.tar.gz")]
    [InlineData("linux-arm64", true, null)]
    [InlineData("win-x64", false, "commitfence-cli-win-x64.zip")]
    [InlineData("win-arm64", false, "commitfence-cli-win-arm64.zip")]
    [InlineData("osx-arm64", false, "commitfence-cli-osx-arm64.tar.gz")]
    [InlineData("osx-x64", false, "commitfence-cli-osx-x64.tar.gz")]
    [InlineData("linux-x64", false, "commitfence-cli-linux-x64.tar.gz")]
    [InlineData("linux-arm64", false, null)]
    public void PlatformSelectsPublishedArchive(string runtime, bool app, string expected)
    {
        Assert.Equal(expected, UpdateChecker.GetPackageName(runtime, app ? PackageKind.App : PackageKind.CommandLine));
    }

    /// <summary>
    /// The lightweight command line has its own archive for Linux x64 only; for any other runtime it has none, and never the
    /// standalone one.
    /// </summary>
    /// <param name="runtime">The runtime identifier the lightweight build names.</param>
    /// <param name="expected">The expected archive file name, or <c>null</c> when there is none.</param>
    [Theory]
    [InlineData("linux-x64", "commitfence-cli-linux-x64-lightweight.tar.gz")]
    [InlineData("linux-arm64", null)]
    [InlineData("ubuntu.24.04-x64", null)]
    [InlineData("win-x64", null)]
    [InlineData("osx-arm64", null)]
    public void LightweightCommandLineSelectsItsOwnArchive(string runtime, string expected)
    {
        Assert.Equal(expected, UpdateChecker.GetPackageName(runtime, PackageKind.LightweightCommandLine));
    }

    /// <summary>
    /// HTTP errors, network failures, and dropped streams return a failed update check with an explanation and product user agent.
    /// </summary>
    /// <param name="caseName">The name of the simulated feed failure case to run.</param>
    [Theory]
    [MemberData(nameof(FeedFailureCaseNames))]
    public async Task FeedFailureReturnsUnavailable(string caseName)
    {
        var testCase = FindFeedFailureCase(caseName);

        using(var folder = new TestFolder())
        {
            var feed = new LocalFeed(folder.Path) { Status = testCase.Status, ThrowNetworkError = testCase.NoNetwork };

            if(testCase.Dropped)
                feed.DropWhileReading = LocalFeed.FeedUri.ToString();

            var result = await new UpdateChecker(feed.CreateClient(), LocalFeed.FeedUri, new Version(1, 2, 0, 3), "a.zip").CheckAsync(TestContext.Current.CancellationToken);

            Assert.Equal(UpdateCheckStatus.Failed, result.Status);
            Assert.NotNull(result.Problem);
            if(testCase.Problem != null)
                Assert.Contains(testCase.Problem, result.Problem, StringComparison.Ordinal);
            Assert.Null(result.Release);
            Assert.True(testCase.Why.Length > 0);

            // the request that failed named the product and its version
            if(!testCase.NoNetwork)
                Assert.Equal("CommitFence/1.2.0.3", feed.UserAgents[0]);
        }
    }

    private static TheoryData<string> CreateReleaseSelectionCaseNames()
    {
        var names = new TheoryData<string>();

        foreach(var testCase in _releaseSelectionCases)
        {
            names.Add(testCase.Why);
        }

        return names;
    }

    private static TheoryData<string> CreateFeedFailureCaseNames()
    {
        var names = new TheoryData<string>();

        foreach(var testCase in _feedFailureCases)
        {
            names.Add(testCase.Why);
        }

        return names;
    }

    private static ReleaseSelectionCase FindReleaseSelectionCase(string caseName)
    {
        foreach(var testCase in _releaseSelectionCases)
        {
            if(string.CompareOrdinal(testCase.Why, caseName) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown release selection case: " + caseName);
    }

    private static FeedFailureCase FindFeedFailureCase(string caseName)
    {
        foreach(var testCase in _feedFailureCases)
        {
            if(string.CompareOrdinal(testCase.Why, caseName) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown feed failure case: " + caseName);
    }
}