using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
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
        var settingsFile = new SettingsFile(_fileSystem, new SettingsReader(languages));
        var settings = new SettingsInTree(_fileSystem, settingsFile, "1.0.0.0");
        var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
        var namedFiles = new NamedFilesReview(new FixedClock(DateTimeOffset.UnixEpoch), settings, new FileReviewer(_fileSystem, languages, analyses));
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
            Review = new ReviewService(namedFiles, null, null),
            Settings = new SettingsService(_fileSystem, _settingsLock, languages),
            Structure = new StructureService(new StructureServiceParts
            {
                Files = _fileSystem,
                SettingsLock = _settingsLock,
                Languages = languages,
                Git = new FakeGit(_folder),
                Judgments = new FileStructureJudgments(DataFolder, _fileSystem)
            }),
            Clock = new FixedClock(DateTimeOffset.UnixEpoch)
        }, environment);

        var exitCode = runner.Run(arguments);

        return new CommandResult(exitCode, output.ToString(), error.ToString());
    }

    public CommandResult Run(params string[] arguments)
    {
        return RunWithInput(string.Empty, arguments);
    }
}