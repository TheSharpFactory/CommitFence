using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The command line of the product over its real rule and review services and the real C# plug-in, in a folder of the test:
/// the way <c>commitfence rules ...</c> and <c>commitfence review --files ...</c> run, with the streams in memory and the
/// dotnet command handed in by the test.
/// </summary>
internal sealed class CommandHarness
{
    private readonly string _folder;
    private readonly ISettingsLock _settingsLock;
    private readonly IProcessRunner _processRunner;
    private readonly IFileSystem _fileSystem;

    public CommandHarness(string folder, IProcessRunner processRunner = null, ISettingsLock settingsLock = null, IFileSystem fileSystem = null)
    {
        _folder = folder;
        _fileSystem = fileSystem == null ? new SystemFileSystem() : fileSystem;
        _processRunner = processRunner == null ? new FakeDotnet() : processRunner;
        DataFolder = new TestDataFolder(Path.Combine(folder, "data"));
        _settingsLock = settingsLock == null ? new FileSettingsLock(DataFolder) : settingsLock;
    }

    public TestDataFolder DataFolder { get; }

    /// <summary>
    /// Runs the command line in the folder of the harness; the text is what standard input holds.
    /// </summary>
    public CommandResult RunWithInput(string input, params string[] arguments)
    {
        var languages = new List<ILanguage> { new CSharpLanguage(_processRunner, _fileSystem) };
        var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
        var clock = new FixedClock(DateTimeOffset.UnixEpoch);
        var output = new StringWriter();
        var error = new StringWriter();
        var environment = new CommandEnvironment
        {
            CurrentFolder = _folder,
            ProgramFolder = _folder,
            ProgramPath = Path.Combine(_folder, "commitfence"),
            Input = new StringReader(input),
            Output = output,
            Error = error,
            ShowTrace = false
        };
        var runner = new CommandRunner(new CommitFenceServices
        {
            Rules = new RuleService(_fileSystem, _settingsLock, languages, analyses),
            Review = CreateReviewService(languages, analyses, clock),
            Settings = new SettingsService(_fileSystem, _settingsLock, languages),
            Structure = new StructureService(new StructureServiceParts
            {
                Files = _fileSystem,
                SettingsLock = _settingsLock,
                Languages = languages,
                Git = new FakeGit(_folder),
                Judgments = new FileStructureJudgments(DataFolder, _fileSystem)
            }),
            Clock = clock
        }, environment);

        var exitCode = runner.Run(arguments);

        return new CommandResult(exitCode, output.ToString(), error.ToString());
    }

    public CommandResult Run(params string[] arguments)
    {
        return RunWithInput(string.Empty, arguments);
    }

    private ReviewService CreateReviewService(IReadOnlyList<ILanguage> languages, IReadOnlyList<ICodeAnalysis> analyses, IClock clock)
    {
        var noProcess = new NoProcessRunner();
        var git = new GitCommandLine(noProcess);

        return CompositionRoot.CreateReviewService(new ReviewServiceRequest
        {
            Parts = new CompositionParts
            {
                FileSystem = _fileSystem,
                Clock = clock,
                ProcessRunner = noProcess,
                DataFolder = DataFolder,
                Git = git,
                ProductInfo = new FixedProduct()
            },
            Languages = languages,
            Analyses = analyses,
            SettingsFile = new SettingsFile(_fileSystem, new SettingsReader(languages)),
            Status = git,
            UnstagedChanges = new UnstagedGitChanges(noProcess)
        });
    }
}