using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Core.Setup;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>Doctor reads the repository and machine facts and prints the shared report.</summary>
public sealed class DoctorTests
{
    private static string GlobalJson { get; } = /*lang=json,strict*/ "{\n  \"sdk\": {\n    \"version\": \"10.0.100\",\n    \"rollForward\": \"disable\"\n  }\n}\n";
    private static readonly SystemFileSystem _files = new SystemFileSystem();

    private static readonly ProgramFloorCase[] _programFloorCases = new ProgramFloorCase[]
    {
        new ProgramFloorCase { Name = "commitfence.path unset fails", Configured = false, Exists = false, Version = "1.2.3.0", Outcome = DoctorOutcome.Fails, Found = "commitfence.path is not set." },
        new ProgramFloorCase { Name = "commitfence.path missing on disk fails", Configured = true, Exists = false, Version = "1.2.3.0", Outcome = DoctorOutcome.Fails, Found = "commitfence.path points at {path}, which is not there." },
        new ProgramFloorCase { Name = "configured version below repository floor fails", Configured = true, Exists = true, Version = "0.2", Outcome = DoctorOutcome.Fails, Found = "commitfence.path is {path}, version 0.2. The repository asks for 1.0.0.0 or later." },
        new ProgramFloorCase { Name = "configured version meeting repository floor passes", Configured = true, Exists = true, Version = "1.2.3.0", Outcome = DoctorOutcome.Passes, Found = "commitfence.path is {path}, version 1.2.3.0. The repository asks for 1.0.0.0 or later." }
    };

    private static readonly SdkSelectionCase[] _sdkSelectionCases = new SdkSelectionCase[]
    {
        new SdkSelectionCase { Name = "global.json pinned SDK missing when rollForward disabled", GlobalJson = GlobalJson, Selected = false, Found = "global.json asks for 10.0.100 and does not roll forward; this machine has 11.0.100 only." },
        new SdkSelectionCase { Name = "no global.json selects newest net11 SDK", GlobalJson = null, Selected = true, Found = "No global.json, so the newest: 11.0.100, which builds net11.0." },
        new SdkSelectionCase { Name = "global.json pinned SDK installed passes", GlobalJson = GlobalJson, Selected = true, Found = "global.json asks for 10.0.100 and dotnet selects 10.0.100." }
    };

    private static readonly SdkMarkersCase[] _sdkMarkersCases = new SdkMarkersCase[]
    {
        new SdkMarkersCase { Name = "compact global.json marks lines 3 and 4", GlobalJson = GlobalJson, VersionLine = 3, RollForwardLine = 4 },
        new SdkMarkersCase { Name = "nested properties and comments mark sdk lines 8 and 4", GlobalJson = /*lang=json*/ "{\r\n  \"version\": \"10.0.100\",\r\n  \"sdk\": {\r\n    \"rollForward\": \"disable\",\r\n    \"extra\": {\"version\": \"10.0.100\"},\r\n    // The pinned SDK\r\n\r\n    \"version\":\r\n      \"10.0.100\",\r\n  },\r\n  \"rollForward\": \"latestMajor\"\r\n}", VersionLine = 8, RollForwardLine = 4 }
    };

    private static readonly DoctorCommandFailureCase[] _doctorCommandFailureCases = new DoctorCommandFailureCase[]
    {
        new DoctorCommandFailureCase { Name = "late hook after git lfs", Script = HookScripts.LateHookScript, Line = 4, Verdict = "Until it is fixed, a push that sends a commit ends as Review incomplete and is refused." },
        new DoctorCommandFailureCase { Name = "late hook after local script", Script = HookScripts.LateShellHookScript, Line = 4, Verdict = "Until it is fixed, a push that sends a commit can end as Review incomplete and be refused." },
        new DoctorCommandFailureCase { Name = "hook without exit guard", Script = HookScripts.NoStopHookScript, Line = 2, Verdict = "Until it is fixed, a review that refuses a push may not stop it." }
    };

    private static readonly MeaningVersionCase[] _meaningVersionCases = new MeaningVersionCase[]
    {
        new MeaningVersionCase { Name = "missing hook program falls back to program path and passes", HookExists = false, ComponentVersion = FixedProduct.ProgramVersion, Outcome = DoctorOutcome.Passes },
        new MeaningVersionCase { Name = "existing hook program with matching component version passes", HookExists = true, ComponentVersion = "0.2", Outcome = DoctorOutcome.Passes },
        new MeaningVersionCase { Name = "existing hook program with mismatched component version fails", HookExists = true, ComponentVersion = FixedProduct.ProgramVersion, Outcome = DoctorOutcome.Fails }
    };

    /// <summary>
    /// The program version floor case names evaluated by <see cref="ComparesTheConfiguredProgramWithTheRepositoryFloor"/>.
    /// </summary>
    public static TheoryData<string> ProgramFloorCaseNames { get; } = NamedCases.Names(_programFloorCases);

    /// <summary>
    /// The SDK selection case names evaluated by <see cref="ExplainsTheSdkSelectionMadeByDotnet"/>.
    /// </summary>
    public static TheoryData<string> SdkSelectionCaseNames { get; } = NamedCases.Names(_sdkSelectionCases);

    /// <summary>
    /// The SDK marker case names evaluated by <see cref="MarksTheSdkVersionAndRollForwardPolicy"/>.
    /// </summary>
    public static TheoryData<string> SdkMarkersCaseNames { get; } = NamedCases.Names(_sdkMarkersCases);

    /// <summary>
    /// The failing doctor command case names evaluated by <see cref="CommandShowsFailureWithSourceAndThenAReadyRepository"/>.
    /// </summary>
    public static TheoryData<string> DoctorCommandFailureCaseNames { get; } = NamedCases.Names(_doctorCommandFailureCases);

    /// <summary>
    /// The meaning component version case names evaluated by <see cref="MeaningUsesTheExistingConfiguredProgramAndItsVersion"/>.
    /// </summary>
    public static TheoryData<string> MeaningVersionCaseNames { get; } = NamedCases.Names(_meaningVersionCases);

    /// <summary>
    /// The hook program check verifies <c>commitfence.path</c> exists on disk and meets the repository <c>requires</c> floor.
    /// </summary>
    /// <param name="caseName">The name of the program floor case to run.</param>
    [Theory]
    [MemberData(nameof(ProgramFloorCaseNames))]
    public void ComparesTheConfiguredProgramWithTheRepositoryFloor(string caseName)
    {
        var testCase = NamedCases.Find(_programFloorCases, caseName);

        using(var folder = new TestFolder())
        {
            var program = Path.Combine(folder.Path, "commitfence");

            DoctorFixtures.Write(Path.Combine(folder.Path, SettingsFileName.Default), /*lang=json,strict*/ """{"requires":"1.0.0.0","rules":[]}""");

            if(testCase.Exists)
                DoctorFixtures.Write(program, "");

            var git = new DoctorGitStub(folder.Path) { ProgramSetting = testCase.Configured ? program : null };
            var check = new HookProgramDoctorCheck(git, _files, new SettingsFile(_files, new SettingsReader(Array.Empty<ILanguage>())));
            var result = check.Run(DoctorFixtures.Context(git.Repository, testCase.Version));

            Assert.Equal(testCase.Outcome, result.Outcome);
            Assert.Equal(testCase.Found.Replace("{path}", program, StringComparison.Ordinal), result.Found.ToString());
        }
    }

    /// <summary>
    /// The C# SDK doctor check explains whether dotnet matches <c>global.json</c> or picks the newest installed SDK.
    /// </summary>
    /// <param name="caseName">The name of the SDK selection case to run.</param>
    [Theory]
    [MemberData(nameof(SdkSelectionCaseNames))]
    public void ExplainsTheSdkSelectionMadeByDotnet(string caseName)
    {
        var testCase = NamedCases.Find(_sdkSelectionCases, caseName);

        using(var folder = new TestFolder())
        {
            var repository = new RepositoryLocation(folder.Path, Path.Combine(folder.Path, ".git"));
            var global = Path.Combine(folder.Path, "global.json");

            if(testCase.GlobalJson != null)
                DoctorFixtures.Write(global, testCase.GlobalJson);

            var runner = Dotnet(testCase.Selected, testCase.GlobalJson == null ? "11.0.100" : "10.0.100");
            var data = new FolderOfTest(Path.Combine(folder.Path, "data"));
            var language = new CSharpLanguage(runner, _files, data);
            var result = language.DoctorChecks[0].Run(DoctorFixtures.Context(repository));

            Assert.Equal(testCase.Selected ? DoctorOutcome.Passes : DoctorOutcome.Fails, result.Outcome);
            Assert.Equal(testCase.Found, result.Found.ToString());
            Assert.Equal(testCase.Selected && testCase.GlobalJson != null ? "10.0.100" : "11.0.100", result.SdkVersion);
            Assert.Equal(testCase.Selected ? null : 3, DoctorFixtures.ExcerptLineOf(result));
        }
    }

    /// <summary>
    /// The C# SDK doctor check highlights the <c>sdk.version</c> and <c>sdk.rollForward</c> lines inside <c>global.json</c>.
    /// </summary>
    /// <param name="caseName">The name of the SDK markers case to run.</param>
    [Theory]
    [MemberData(nameof(SdkMarkersCaseNames))]
    public void MarksTheSdkVersionAndRollForwardPolicy(string caseName)
    {
        var testCase = NamedCases.Find(_sdkMarkersCases, caseName);

        using(var folder = new TestFolder())
        {
            var repository = new RepositoryLocation(folder.Path, Path.Combine(folder.Path, ".git"));

            DoctorFixtures.Write(Path.Combine(folder.Path, "global.json"), testCase.GlobalJson);
            var language = new CSharpLanguage(Dotnet(false, "10.0.100"), _files, new FolderOfTest(folder.Path));

            var result = language.DoctorChecks[0].Run(DoctorFixtures.Context(repository));

            var fix = Assert.IsType<DoctorFix>(result.Fix);
            var excerpt = Assert.IsType<DoctorExcerpt>(fix.Excerpt);
            var expectedMarks = new List<int> { testCase.VersionLine, testCase.RollForwardLine };

            expectedMarks.Sort();

            Assert.Equal(testCase.VersionLine, DoctorFixtures.SingleActionOfKind(fix.Actions, DoctorActionKind.OpenFile).Line);
            Assert.Equal(expectedMarks, DoctorFixtures.MarkedLineNumbers(excerpt));
        }
    }

    /// <summary>
    /// When <c>git</c> is missing from PATH, only the first doctor check fails and the remaining six checks stay not checked.
    /// </summary>
    [Fact]
    public void WithoutGitOnlyTheFirstCheckFails()
    {
        using(var folder = new TestFolder())
        {
            var runner = new ScriptedProcessRunner()
                .Route(IsGitVersionRequest, new FixedProcessAnswer(ScriptedProcessRunner.Failure(-1, "missing")).Answer);
            var data = new FolderOfTest(Path.Combine(folder.Path, "data"));
            var service = Service(new DoctorServiceRequest
            {
                Folder = folder.Path,
                Git = new GitCommandLine(runner, data),
                DataFolder = data,
                GitRunner = runner,
                Dotnet = new ScriptedProcessRunner()
            });

            var report = service.Check(folder.Path);

            Assert.False(report.Ready);
            Assert.Equal(7, report.Checks.Count);
            Assert.Equal(DoctorOutcome.Fails, report.Checks[0].Outcome);
            Assert.Equal("git was not found on the PATH.", report.Checks[0].Found.ToString());
            Assert.Equal("Not checked: it needs git to find the program.", report.Checks[1].Found.ToString());

            for(var i = 1; i < report.Checks.Count; i++)
            {
                Assert.Equal(DoctorOutcome.NotChecked, report.Checks[i].Outcome);
            }

            Assert.Single(runner.Requests);
        }
    }

    /// <summary>
    /// The <c>doctor</c> CLI command shows excerpts and verdicts for failing hooks, refuses <c>--fix</c>, and passes once repaired.
    /// </summary>
    /// <param name="caseName">The name of the doctor command failure case to run.</param>
    [Theory]
    [MemberData(nameof(DoctorCommandFailureCaseNames))]
    public void CommandShowsFailureWithSourceAndThenAReadyRepository(string caseName)
    {
        var testCase = NamedCases.Find(_doctorCommandFailureCases, caseName);

        using(var sandbox = new GitSandbox())
        {
            var repo = sandbox.CreateRepository("doctor");
            var path = Path.Combine("hooks", "pre-push");
            var program = Path.Combine(repo.Folder, "commitfence");

            repo.Git("config", "core.hooksPath", "hooks");
            repo.Git("config", "commitfence.path", program);
            repo.Write(path, testCase.Script);
            repo.Write("commitfence", "");
            repo.Write("analyzers/CF.Meaning.dll", "");
            repo.Write(".editorconfig", "[*.cs]\ndotnet_diagnostic.CA1822.severity = error\n");
            var data = new FolderOfTest(sandbox.DataFolder);
            var service = Service(new DoctorServiceRequest
            {
                Folder = repo.Folder,
                Git = new GitCommandLine(sandbox.Runner, data),
                DataFolder = data,
                GitRunner = sandbox.Runner,
                Dotnet = Dotnet(true, "11.0.100")
            });

            var failing = RunCommand(repo.Folder, service, "doctor");

            Assert.Equal(ExitCode.Blocked, failing.ExitCode);
            Assert.StartsWith("1 check fails", failing.Output, StringComparison.Ordinal);
            Assert.Contains("[Pass] The .NET SDK the repository needs is installed", failing.Output, StringComparison.Ordinal);
            Assert.Contains("[Pass] .editorconfig is found", failing.Output, StringComparison.Ordinal);
            Assert.Contains(testCase.Verdict, failing.Output, StringComparison.Ordinal);
            Assert.Contains($"> {testCase.Line} | " + LineAt(testCase.Script, testCase.Line), failing.Output, StringComparison.Ordinal);

            if(string.CompareOrdinal(testCase.Script, HookScripts.LateShellHookScript) == 0)
            {
                Assert.Contains("  Now", failing.Output, StringComparison.Ordinal);
                Assert.Contains("> 3 | ./check", failing.Output, StringComparison.Ordinal);
                Assert.Contains("  After the move", failing.Output, StringComparison.Ordinal);
                Assert.Contains("> 2 | " + HookLine.PrePush, failing.Output, StringComparison.Ordinal);
            }
            else
            {
                Assert.DoesNotContain("After the move", failing.Output, StringComparison.Ordinal);

                if(string.CompareOrdinal(testCase.Script, HookScripts.LateHookScript) == 0)
                    Assert.Contains("reads the same input", failing.Output, StringComparison.Ordinal);
            }

            Assert.Contains("This machine", failing.Output, StringComparison.Ordinal);
            Assert.Contains("Checked 1970-01-01 00:00:00 +00:00, in 0.0 s", failing.Output, StringComparison.Ordinal);
            Assert.Empty(failing.Error);
            Assert.Equal(testCase.Script, File.ReadAllText(Path.Combine(repo.Folder, path)));
            Assert.False(Directory.Exists(data.RootFolder));

            repo.Write(path, HookScripts.FirstHookScript);
            var ready = RunCommand(repo.Folder, service, "doctor");

            Assert.Equal(ExitCode.Passed, ready.ExitCode);
            Assert.StartsWith("Ready for pushes", ready.Output, StringComparison.Ordinal);
            Assert.Equal(ExitCode.BadSettingsOrUsage, RunCommand(repo.Folder, service, "doctor", "--fix").ExitCode);
        }
    }

    /// <summary>
    /// Inspecting a private snapshot reports absent, clean, index-locked, and out-of-order states without modifying tracked files.
    /// </summary>
    [Fact]
    public void SnapshotInspectionDetectsTrackedDamageWithoutRepairingIt()
    {
        using(var sandbox = new GitSandbox())
        {
            var repo = sandbox.CreateRepository("copy");
            var data = new FolderOfTest(sandbox.DataFolder);
            var git = new GitCommandLine(sandbox.Runner, data);
            var store = new GitSnapshotStore(sandbox.Runner, data);
            var repository = git.FindRepository(repo.Folder);

            var absent = store.Inspect(repository);

            Assert.Equal(PrivateCopyState.Absent, absent.State);
            Assert.False(Directory.Exists(absent.Folder));

            repo.Write("tracked.txt", "tracked\n");
            repo.Commit("Add tracked file");
            var copy = store.MoveTo(repository, git.ResolveTree(repository, "HEAD"));
            var tracked = Path.Combine(copy, "tracked.txt");

            DoctorFixtures.Write(Path.Combine(copy, "untracked.txt"), "untracked");

            Assert.Equal(PrivateCopyState.InOrder, store.Inspect(repository).State);

            var lockPath = Path.Combine(absent.Folder, "index.lock");

            DoctorFixtures.Write(lockPath, "");
            var check = new PrivateCopyDoctorCheck(store);
            var locked = check.Run(DoctorFixtures.Context(repository));

            Assert.Equal(DoctorOutcome.Fails, locked.Outcome);
            Assert.Equal("The private copy's index is locked by a review that stopped.", locked.Found.ToString());
            Assert.Contains(lockPath, locked.Fix.Text.ToString(), StringComparison.Ordinal);
            Assert.True(DoctorFixtures.HasCopyTextAction(locked.Fix.Actions, lockPath));
            File.Delete(lockPath);

            File.Delete(tracked);

            Assert.Equal(PrivateCopyState.OutOfOrder, store.Inspect(repository).State);
            Assert.False(File.Exists(tracked));
        }
    }

    /// <summary>
    /// The meaning analyzer check reads <c>CF.Meaning.dll</c> beside the existing configured program and compares its version.
    /// </summary>
    /// <param name="caseName">The name of the meaning version case to run.</param>
    [Theory]
    [MemberData(nameof(MeaningVersionCaseNames))]
    public void MeaningUsesTheExistingConfiguredProgramAndItsVersion(string caseName)
    {
        var testCase = NamedCases.Find(_meaningVersionCases, caseName);

        using(var folder = new TestFolder())
        {
            var program = Path.Combine(folder.Path, "commitfence");
            var hooked = Path.Combine(folder.Path, "hooked", "commitfence");
            var git = new DoctorGitStub(folder.Path) { ProgramSetting = hooked };

            if(testCase.HookExists)
                DoctorFixtures.Write(hooked, "");

            var installation = Path.GetDirectoryName(testCase.HookExists ? hooked : program);

            DoctorFixtures.Write(Path.Combine(installation, "analyzers", "CF.Meaning.dll"), "");
            var machine = new DoctorMachineStub(program) { Version = "0.2", ComponentVersion = testCase.ComponentVersion };
            var context = new DoctorContext(git.Repository)
            {
                ProgramPath = program,
                ProgramVersion = FixedProduct.ProgramVersion,
                Machine = machine,
                Git = git
            };
            var language = new CSharpLanguage(new ScriptedProcessRunner(), _files, new FolderOfTest(folder.Path));

            Assert.Equal(testCase.Outcome, language.DoctorChecks[1].Run(context).Outcome);
        }
    }

    private static string LineAt(string text, int oneBasedLine)
    {
        var remaining = text.AsSpan();

        for(var i = 1; i < oneBasedLine; i++)
        {
            var end = remaining.IndexOf('\n');

            if(end < 0)
                return string.Empty;

            remaining = remaining.Slice(end + 1);
        }

        var lineEnd = remaining.IndexOf('\n');

        if(lineEnd >= 0)
            remaining = remaining.Slice(0, lineEnd);

        return remaining.ToString();
    }

    private static bool IsGitVersionRequest(ProcessRequest request)
    {
        return string.CompareOrdinal(request.FileName, "git") == 0 && new RequestWithArgument("--version").Matches(request);
    }

    private static ScriptedProcessRunner Dotnet(bool selected, string version)
    {
        var versionResult = selected
            ? ScriptedProcessRunner.Output(version + "\n")
            : ScriptedProcessRunner.Failure(1, "No compatible SDK is installed");
        var versionAnswer = new FixedProcessAnswer(versionResult);
        var listSdksAnswer = new FixedProcessAnswer(ScriptedProcessRunner.Output("11.0.100 [sdk]\n"));

        return new ScriptedProcessRunner()
            .Route(new RequestWithArgument("--version").Matches, versionAnswer.Answer)
            .Route(new RequestWithArgument("--list-sdks").Matches, listSdksAnswer.Answer);
    }

    private static DoctorService Service(DoctorServiceRequest request)
    {
        var languages = new List<ILanguage> { new CSharpLanguage(request.Dotnet, _files, request.DataFolder) };

        return new DoctorService(new DoctorServiceParts
        {
            Clock = new FixedClock(DateTimeOffset.UnixEpoch),
            Product = new FixedProduct(),
            Git = request.Git,
            Machine = DoctorFixtures.Context(new RepositoryLocation(request.Folder, "")).Machine,
            DataFolder = request.DataFolder,
            Files = _files,
            Snapshots = new GitSnapshotStore(request.GitRunner, request.DataFolder),
            Settings = new SettingsFile(_files, new SettingsReader(languages)),
            Languages = languages
        });
    }

    private static CommandOutcome RunCommand(string folder, IDoctorService service, params string[] arguments)
    {
        using(var output = new StringWriter())
        {
            using(var error = new StringWriter())
            {
                var environment = new CommandEnvironment
                {
                    CurrentFolder = folder,
                    ProgramFolder = folder,
                    ProgramPath = Path.Combine(folder, "commitfence"),
                    Input = TextReader.Null,
                    Output = output,
                    Error = error,
                    ShowTrace = false
                };
                var runner = new CommandRunner(new CommitFenceServices { Doctor = service }, environment);

                return new CommandOutcome(runner.Run(arguments), output.ToString(), error.ToString());
            }
        }
    }
}