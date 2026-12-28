using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CF.Adapters.Updates;
using CF.Core.Updates;
using Xunit;

namespace CF.Tests;

/// <summary>
/// Installing a release: the signature that makes a download one of ours, the lock against a second update, Cancel and the point
/// after which it no longer works, the swap that puts every file back when it fails, and replacing a program that is running.
/// </summary>
public sealed class UpdateInstallerTests
{
    private static readonly string _appName = ReleaseFixtures.Program("commitfenceapp");
    private static readonly string _cliName = ReleaseFixtures.Program("commitfence");
    private static readonly bool[] _expectedRefused = new bool[] { true };

    /// <summary>
    /// Verifies a signature produced by the release workflow's ECDSA P-256 signing command and rejects tampered or malformed inputs.
    /// </summary>
    [Fact]
    public void WorkflowSignatureVerifiesWithRuntimeVerifier()
    {
        // the release workflow signs with "openssl dgst -sha256 -sign"; this signature was made that way, with a throwaway key
        var publicKey = "-----BEGIN PUBLIC KEY-----\n" +
            "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEKy5uyjzLcy+rwR0MA6mLiSWhxPpM\n" +
            "P590gTIWh+UEGCx4eP2pChuEpiUNLxd/6Gexb5KkByWek/qaB8xvmfd/sQ==\n" +
            "-----END PUBLIC KEY-----\n";
        var signature = Convert.FromBase64String("MEQCICyAAwCcCFPfm0ZjSCWBVxJsxO/SvoXlfHrrusV+RpIWAiBNjCQzUar/9vSHawkDWw4RI3gZCJ4RFWNQomCEKXV3Bw==");
        var checksums = Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  CommitFence-win-x64.zip\n");

        Assert.True(UpdateSignature.IsValid(checksums, signature, publicKey));

        // the same signature does not hold for other data, for a signature that is not one, or for none
        var changed = (byte[])checksums.Clone();

        changed[0] = (byte)'1';
        Assert.False(UpdateSignature.IsValid(changed, signature, publicKey));
        Assert.False(UpdateSignature.IsValid(checksums, Encoding.UTF8.GetBytes("not a signature"), publicKey));
        Assert.False(UpdateSignature.IsValid(checksums, null, publicKey));
    }

    /// <summary>
    /// A default <see cref="UpdateInstaller"/> uses the embedded CommitFence public verification key.
    /// </summary>
    [Fact]
    public void DefaultInstallerUsesReleaseVerificationKey()
    {
        // an installer that was not given a key trusts the one built into the program, and that is the key CommitFence releases with
        var request = new UpdateInstallRequest { Release = new ReleaseInfo { Version = new Version(1, 0) }, Location = new InstallLocation(), CurrentVersion = new Version(1, 0) };
        var installer = new UpdateInstaller(new HttpClient(), request);

        using(var key = ECDsa.Create())
        {
            key.ImportFromPem(installer.TrustedKey);

            Assert.Equal(256, key.KeySize);
            Assert.Equal("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEdAF38ZXsmQZFsN2qojcLUpeG+RYX2kKxAV7mX8iIBP1Ak74cR9CP9eKFpDwNTwdimBkzkLpGyGBRZ67Q3EYlDg==", Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        }

        // so a manifest signed with the test key is not one of ours
        var manifest = Encoding.UTF8.GetBytes("x");

        Assert.False(UpdateSignature.IsValid(manifest, TestSigning.Sign(manifest), installer.TrustedKey));
    }

    /// <summary>
    /// The real updater, started from the command line in an installed folder, installs the signed download that folder takes: the
    /// command line's where it is on its own, the app's where the app is beside it.
    /// </summary>
    /// <param name="withApp"><c>true</c> when the app is beside the command line; <c>false</c> when the command line is on its own.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InstalledFolderTakesItsOwnSignedDownload(bool withApp)
    {
        using(var folder = new TestFolder())
        {
            var kind = withApp ? PackageKind.App : PackageKind.CommandLine;
            var platform = OperatingSystem.IsWindows() ? AppPlatform.Windows : AppPlatform.Linux;
            var program = Path.Combine(ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), kind).Folder, _cliName);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));
            var packageName = UpdateChecker.GetPackageName(RuntimeInformation.RuntimeIdentifier, kind);

            ReleaseFixtures.PublishPackage(feed, packageName, kind, null);
            var updater = new ReleaseUpdater(new ReleaseUpdaterParts
            {
                Http = feed.CreateClient(),
                Feed = LocalFeed.FeedUri,
                CurrentVersion = new Version(1, 0, 0, 0),
                Location = InstallLocation.Find(program, platform),
                TrustedKey = TestSigning.PublicKey
            });

            var result = await updater.CheckAsync(TestContext.Current.CancellationToken);

            Assert.Equal(UpdateCheckStatus.Available, result.Status);
            Assert.Null(updater.FindProblem(result.Release));

            await updater.InstallAsync(result.Release, null, null);

            var app = Path.Combine(Path.GetDirectoryName(program), _appName);

            Assert.Contains(LocalFeed.Address + packageName, feed.Requests);
            Assert.Equal("new cli", File.ReadAllText(program));
            Assert.Equal(withApp, File.Exists(app));
            if(withApp)
                Assert.Equal("new app", File.ReadAllText(app));
        }
    }

    /// <summary>
    /// A concurrent updater refuses to start and leaves active staging and backup files untouched until the lock is released.
    /// </summary>
    [Fact]
    public async Task ConcurrentUpdaterLeavesActiveStagingAlone()
    {
        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.App);
            var staging = Path.Combine(install.Folder, UpdateInstaller.StagingFolderName);

            Directory.CreateDirectory(staging);
            File.WriteAllText(Path.Combine(staging, "CommitFence-test.zip"), "half a download");
            File.WriteAllText(Path.Combine(install.Folder, _appName + UpdateInstaller.OldSuffix), "left over");
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));
            var release = ReleaseFixtures.PublishPackage(feed, "CommitFence-test.zip", PackageKind.App, null);

            // the first copy is updating: it holds the lock of the download folder
            using(new FileStream(Path.Combine(staging, UpdateInstaller.LockFileName), FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Assert.True(UpdateInstaller.IsStagingInUse(staging));
                var before = ReleaseFixtures.Snapshot(install.Folder);

                // a second copy starts: its clean-up leaves everything alone (the old files are what the first would put back) ...
                Assert.True(UpdateInstaller.TryCleanUp(install.Folder));
                Assert.Equal(before, ReleaseFixtures.Snapshot(install.Folder));

                // ... and its own update stops without touching anything or asking the feed
                var error = await Assert.ThrowsAsync<UpdateException>(ReleaseFixtures.CreateInstaller(feed, ReleaseFixtures.InstallRequest(release, install, null, null)).RunAsync);

                Assert.StartsWith("Another copy of the program is updating", error.Message, StringComparison.Ordinal);
                Assert.Equal(before, ReleaseFixtures.Snapshot(install.Folder));
                Assert.Empty(feed.Requests);
            }

            // once the first copy is done, what it left is cleaned up
            Assert.False(UpdateInstaller.IsStagingInUse(staging));
            Assert.True(UpdateInstaller.TryCleanUp(install.Folder));
            Assert.False(Directory.Exists(staging));
            Assert.False(File.Exists(Path.Combine(install.Folder, _appName + UpdateInstaller.OldSuffix)));
        }
    }

    /// <summary>
    /// Cancellation aborts cleanly before file replacement begins and is refused once replacement has started.
    /// </summary>
    [Fact]
    public async Task CancellationEndsAtReplacementBoundary()
    {
        // whichever of Cancel and the replacing comes first wins, and the other is refused
        using(var cancelledFirst = new UpdateCancellation())
        {
            Assert.True(cancelledFirst.TryCancel());
            Assert.False(cancelledFirst.TryBeginReplacing());
            Assert.True(cancelledFirst.IsCancelled);
        }

        using(var replacingFirst = new UpdateCancellation())
        {
            Assert.True(replacingFirst.TryBeginReplacing());
            Assert.False(replacingFirst.TryCancel());
            Assert.False(replacingFirst.Token.IsCancellationRequested);
        }

        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.App);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));
            var release = ReleaseFixtures.PublishPackage(feed, "CommitFence-test.zip", PackageKind.App, null);
            var before = ReleaseFixtures.Snapshot(install.Folder);

            // Cancel during the download: nothing is replaced
            var steps = new RecordingProgress();

            using(var cancellation = new UpdateCancellation())
            {
                var watcher = new CancellingWatcher(steps, cancellation);
                var progress = new ReactingProgress(watcher.OnProgress);

                await Assert.ThrowsAnyAsync<OperationCanceledException>(ReleaseFixtures.CreateInstaller(feed, ReleaseFixtures.InstallRequest(release, install, progress, cancellation)).RunAsync);
            }

            Assert.DoesNotContain(UpdateStage.Replacing, steps.Stages);
            Assert.Equal(before, ReleaseFixtures.Snapshot(install.Folder));

            // Cancel pressed at the moment the files are reported as being replaced is refused, and the update goes through
            ReplacingCancelWatcher replacingWatcher;

            using(var cancellation = new UpdateCancellation())
            {
                replacingWatcher = new ReplacingCancelWatcher(cancellation);
                var progress = new ReactingProgress(replacingWatcher.OnProgress);

                await ReleaseFixtures.CreateInstaller(feed, ReleaseFixtures.InstallRequest(release, install, progress, cancellation)).RunAsync();
            }

            Assert.Equal(_expectedRefused, replacingWatcher.RefusedAtReplacing);
            Assert.Equal("new app", File.ReadAllText(Path.Combine(install.Folder, _appName)));
            Assert.Equal("new cli", File.ReadAllText(Path.Combine(install.Folder, _cliName)));
        }
    }

    /// <summary>
    /// If replacing files fails mid-swap, all previously moved files are restored and a subsequent update succeeds.
    /// </summary>
    [Fact]
    public async Task InterruptedSwapRestoresEveryReplacedFile()
    {
        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.App);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));
            var release = ReleaseFixtures.PublishPackage(feed, "CommitFence-test.zip", PackageKind.App, null);
            var before = ReleaseFixtures.Snapshot(install.Folder);

            // the swap moves the entries of the package one by one: the move of "licenses" fails, after the others were done on any system
            var moves = new MoveFailureRecorder("licenses");
            var installer = ReleaseFixtures.CreateInstaller(feed, ReleaseFixtures.InstallRequest(release, install, null, null));

            installer.FailsMoveOf = moves.ShouldFail;

            var error = await Assert.ThrowsAsync<UpdateException>(installer.RunAsync);

            Assert.Contains("left as it was", error.Message, StringComparison.Ordinal);
            Assert.True(moves.Moved.Count > 1);
            Assert.Equal("licenses", moves.Moved[moves.Moved.Count - 1]);

            // every file that had been replaced is back, and nothing of the update is left
            var after = ReleaseFixtures.Snapshot(install.Folder);
            var expectedKeys = new List<string>(before.Keys) { ProgramLockFile.FileName };
            var actualKeys = new List<string>(after.Keys);

            expectedKeys.Sort(StringComparer.Ordinal);
            actualKeys.Sort(StringComparer.Ordinal);

            Assert.Equal(expectedKeys, actualKeys);
            foreach(var file in before)
            {
                Assert.Equal(file.Value, after[file.Key]);
            }

            // the program is as it was, so the update can be tried again
            await ReleaseFixtures.CreateInstaller(feed, ReleaseFixtures.InstallRequest(release, install, null, null)).RunAsync();
            Assert.Equal("new app", File.ReadAllText(Path.Combine(install.Folder, _appName)));
        }
    }

    /// <summary>
    /// On Windows, a running executable can be renamed out of the way during replacement and cleaned up after it exits.
    /// </summary>
    [Fact]
    public async Task RunningExecutableSurvivesItsOwnReplacement()
    {
        // what makes the update work on Windows: a running program cannot be overwritten or deleted, but it can be renamed
        if(!OperatingSystem.IsWindows())
            Assert.Skip("Renaming over a running program is what Windows forbids and the update works around; Linux and macOS let a running program be renamed or deleted, as the system guarantees.");

        using(var folder = new TestFolder())
        {
            var install = ReleaseFixtures.CreateInstall(Path.Combine(folder.Path, "program"), PackageKind.CommandLine);
            var program = Path.Combine(install.Folder, _cliName);
            var feed = new LocalFeed(Path.Combine(folder.Path, "feed"));
            var release = ReleaseFixtures.PublishPackage(feed, "commitfence-cli-test.zip", PackageKind.CommandLine, null);

            // a disposable program that waits half a minute: a copy of cmd.exe pinging itself
            File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), program, true);
            var start = new ProcessStartInfo(program, "/c ping -n 30 127.0.0.1 >nul") { UseShellExecute = false, CreateNoWindow = true };
            var running = Process.Start(start);

            Assert.NotNull(running);

            using(running)
            {
                try
                {
                    var deleteError = (Exception)null;

                    try
                    {
                        File.Delete(program);
                    }
                    catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
                    {
                        deleteError = exception;
                    }

                    Assert.NotNull(deleteError);

                    await ReleaseFixtures.CreateInstaller(feed, ReleaseFixtures.InstallRequest(release, install, null, null)).RunAsync();

                    Assert.Equal("new cli", File.ReadAllText(program));
                    Assert.False(running.HasExited);

                    // the old program cannot be deleted while it runs: the clean-up leaves it for the next start
                    Assert.False(UpdateInstaller.TryCleanUp(install.Folder));
                    Assert.True(File.Exists(program + UpdateInstaller.OldSuffix));
                }
                finally
                {
                    running.Kill(true);
                    await running.WaitForExitAsync(TestContext.Current.CancellationToken);
                }
            }

            // once it has exited the old image can go
            await UpdateInstaller.CleanUpAsync(install.Folder, 10);
            Assert.False(File.Exists(program + UpdateInstaller.OldSuffix));
        }
    }
}