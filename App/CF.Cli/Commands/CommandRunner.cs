using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Picks the command the arguments name and runs it. Anything it does not know is wrong use.
/// </summary>
internal sealed class CommandRunner
{
    /// <summary>
    /// The name of the command that reviews a change.
    /// </summary>
    public static string ReviewCommandName { get; } = "review";

    /// <summary>
    /// The name of the command that updates the program.
    /// </summary>
    public static string UpdateCommandName { get; } = "update";

    /// <summary>The name of the command that checks readiness for pushes.</summary>
    public static string DoctorCommandName { get; } = "doctor";

    private readonly IProductInfoService _productInfo;
    private readonly IRuleService _ruleService;
    private readonly IReviewService _reviewService;
    private readonly ISetupService _setupService;
    private readonly IUpdater _updater;
    private readonly IDoctorService _doctor;
    private readonly ISettingsService _settings;
    private readonly IStructureService _structure;
    private readonly IClock _clock;
    private readonly IExemptionService _exemptions;
    private readonly IStatsService _stats;
    private readonly IFixService _fixes;
    private readonly IFolderService _folders;
    private readonly CommandEnvironment _environment;
    private readonly string _programPath;
    private readonly string _currentFolder;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly FrozenDictionary<string, Func<string[], ExitCode>> _commands;

    /// <summary>
    /// Creates the runner of the commands.
    /// </summary>
    /// <param name="services">The services the commands use; each command needs only its own.</param>
    /// <param name="environment">Where and with what the command line runs.</param>
    public CommandRunner(CommitFenceServices services, CommandEnvironment environment)
    {
        _productInfo = services.ProductInfo;
        _ruleService = services.Rules;
        _reviewService = services.Review;
        _setupService = services.Setup;
        _updater = services.Updater;
        _doctor = services.Doctor;
        _settings = services.Settings;
        _structure = services.Structure;
        _clock = services.Clock;
        _exemptions = services.Exemptions;
        _stats = services.Stats;
        _fixes = services.Fixes;
        _folders = services.Folders;
        _environment = environment;
        _currentFolder = environment.CurrentFolder;
        _programPath = environment.ProgramPath;
        _output = environment.Output;
        _error = environment.Error;
        _commands = CreateCommands();
    }

    /// <summary>
    /// Runs the command the first argument names; each command checks the arguments it takes. No arguments, or a
    /// command that is not known, is wrong use.
    /// </summary>
    public ExitCode Run(string[] args)
    {
        if(args.Length > 0 && _commands.TryGetValue(args[0], out var command))
            return command(args);

        return Fail(UsageText.Text);
    }

    private FrozenDictionary<string, Func<string[], ExitCode>> CreateCommands()
    {
        var commands = new Dictionary<string, Func<string[], ExitCode>>(StringComparer.Ordinal);

        commands["--help"] = RunHelp;
        commands["-h"] = RunHelp;
        commands["--version"] = RunVersion;
        commands["init"] = RunInit;
        commands[DoctorCommandName] = RunDoctor;
        commands["stats"] = RunStats;
        commands["install"] = RunInstall;
        commands[UpdateCommandName] = RunUpdate;
        commands["catalog"] = RunCatalog;
        commands["rules"] = RunRules;
        commands["settings"] = RunSettings;
        commands["structure"] = RunStructure;
        commands["exemptions"] = RunExemptions;
        commands["fix"] = RunFix;
        commands[ReviewCommandName] = RunReview;

        return commands.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private string DefaultSettingsPath()
    {
        var opened = OpenCurrentFolder();

        if(opened == null || opened.SettingsPath == null)
            return SettingsFileName.PathIn(_currentFolder);

        return opened.SettingsPath;
    }

    private OpenedFolder OpenCurrentFolder()
    {
        return OpenFolder(_currentFolder);
    }

    private OpenedFolder OpenFolder(string folder)
    {
        if(_folders == null)
            return null;

        return _folders.Open(folder);
    }

    private CommandEnvironment SettingsEnvironment()
    {
        return _environment with { CurrentFolder = Path.GetDirectoryName(DefaultSettingsPath()) };
    }

    // --help, -h, --version and doctor take no arguments: given any, it is wrong use

    private ExitCode RunHelp(string[] args)
    {
        if(args.Length != 1)
            return Fail(UsageText.Text);

        _output.WriteLine(UsageText.Text);
        return ExitCode.Passed;
    }

    private ExitCode RunVersion(string[] args)
    {
        if(args.Length != 1)
            return Fail(UsageText.Text);

        return new VersionCommand(_productInfo, _output).Run();
    }

    private ExitCode RunInit(string[] args)
    {
        return new InitCommand(_setupService, _environment).Run(args);
    }

    private ExitCode RunStats(string[] args)
    {
        return new StatsCommand(_stats, _environment).Run(args);
    }

    private ExitCode RunRules(string[] args)
    {
        return new RulesRunner(_ruleService, _environment, OpenFolder).Run(args);
    }

    private ExitCode RunSettings(string[] args)
    {
        return new SettingsCommand(_settings, SettingsEnvironment()).Run(args);
    }

    private ExitCode RunStructure(string[] args)
    {
        return new StructureCommand(_structure, _clock, SettingsEnvironment()).Run(args);
    }

    private ExitCode RunExemptions(string[] args)
    {
        return new ExemptionsCommand(_exemptions, _environment).Run(args);
    }

    private ExitCode RunFix(string[] args)
    {
        return new FixCommand(_folders, _fixes, _environment).Run(args);
    }

    private ExitCode RunReview(string[] args)
    {
        var parsed = ReviewArguments.Parse(args);
        var arguments = parsed.Arguments;

        if(arguments == null)
            return Fail(parsed.Error + Environment.NewLine + UsageText.Text);

        var settingsPath = Path.GetFullPath(arguments.SettingsPath == null ? SettingsFileName.Default : arguments.SettingsPath, _currentFolder);

        try
        {
            return RunReviewCommand(arguments, settingsPath);
        }
        catch(ReviewTargetException exception)
        {
            return Fail(exception.Message);
        }
        catch(SettingsException exception)
        {
            return Fail(SettingsFileName.FormatError(ShownSettingsPath(arguments, settingsPath), exception));
        }
    }

    private static string ShownSettingsPath(ReviewArguments arguments, string settingsPath)
    {
        if(!IsSettingsReadFromWorkingFolder(arguments))
            return settingsPath;

        // no review makes a build, and every one reads the settings file where it lies, in the working folder
        return SettingsFileName.Default + " (in the working folder)";
    }

    private ExitCode RunReviewCommand(ReviewArguments arguments, string settingsPath)
    {
        if(arguments.Mode == ReviewMode.Files)
        {
            var files = new ReviewCommandRequest { SettingsPath = settingsPath, Arguments = arguments };

            return new ReviewCommand(_reviewService, _environment, files, arguments.AsSarif ? _productInfo.Version : string.Empty) { Folders = _folders }.Run();
        }

        var givenPath = arguments.SettingsPath == null ? null : settingsPath;
        var changes = new ReviewCommandRequest { SettingsPath = givenPath, Arguments = arguments };

        return new ChangesReviewCommand(_productInfo, _reviewService, _environment, changes).Run();
    }

    private static bool IsSettingsReadFromWorkingFolder(ReviewArguments arguments)
    {
        return arguments.Mode != ReviewMode.Files && arguments.SettingsPath == null;
    }

    private ExitCode RunInstall(string[] args)
    {
        var arguments = InstallArguments.Parse(args);

        if(arguments.Options == null)
            return Fail(arguments.Error + Environment.NewLine + UsageText.Text);

        if(Path.GetFileNameWithoutExtension(_programPath) != "commitfence")
            return Fail($"install must be run from the commitfence program itself, not from {_programPath}.");

        var report = _setupService.Install(OperatingSystem.IsWindows() ? _programPath.Replace('\\', '/') : _programPath, arguments.Options);

        return new SetupCommand(_output, _error).Show(report);
    }

    private ExitCode RunUpdate(string[] args)
    {
        var checkOnly = args.Length == 2 && args[1] == "--check";

        if(args.Length > 2 || (args.Length == 2 && !checkOnly))
            return Fail("update takes only --check." + Environment.NewLine + UsageText.Text);

        return new UpdateCommand(_updater, _output, _error, checkOnly).Run();
    }

    private ExitCode RunDoctor(string[] args)
    {
        if(args.Length != 1)
            return Fail(UsageText.Text);

        return new DoctorCommand(_doctor, _output).Run(_currentFolder);
    }

    private ExitCode RunCatalog(string[] args)
    {
        if(args.Length > 3)
            return Fail("catalog takes at most a language and an artifact type." + Environment.NewLine + UsageText.Text);

        try
        {
            return new CatalogCommand(_ruleService, _output, args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null).Run();
        }
        catch(RuleChangeException exception)
        {
            return Fail(exception.Message);
        }
    }

    private ExitCode Fail(string message)
    {
        _error.WriteLine(message);
        return ExitCode.BadSettingsOrUsage;
    }
}