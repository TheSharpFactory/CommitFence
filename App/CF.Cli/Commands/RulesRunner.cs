using System;
using System.IO;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Runs the <c>rules</c> commands: reads the arguments, finds the settings file and hands the subcommand to its class.
/// A refusal of the rule service is printed as one plain message with exit code 3.
/// </summary>
internal sealed class RulesRunner
{
    private readonly IRuleService _ruleService;
    private readonly CommandEnvironment _environment;
    private readonly Func<string, OpenedFolder> _openFolder;

    // the current folder is opened only when no settings file is named, and the folder of a file a rule is tried on to know
    // its repository; nothing comes back when no folder can be opened
    public RulesRunner(IRuleService ruleService, CommandEnvironment environment, Func<string, OpenedFolder> openFolder)
    {
        _ruleService = ruleService;
        _environment = environment;
        _openFolder = openFolder;
    }

    public ExitCode Run(string[] args)
    {
        var arguments = RulesArguments.Parse(args);

        if(arguments.Error != null)
            return Fail(arguments.Error + Environment.NewLine + UsageText.Text);

        var opened = arguments.SettingsPath == null ? _openFolder(_environment.CurrentFolder) : null;
        var settingsPath = arguments.SettingsPath == null ? DefaultSettingsPath(opened) : Path.GetFullPath(arguments.SettingsPath, _environment.CurrentFolder);

        try
        {
            return RunSubcommand(arguments, settingsPath, RepositoryOf(opened));
        }
        catch(SettingsException exception)
        {
            return Fail(SettingsFileName.FormatError(settingsPath, exception));
        }
        catch(RuleChangeException exception)
        {
            return Fail(exception.Message);
        }
    }

    private string DefaultSettingsPath(OpenedFolder opened)
    {
        if(opened == null || opened.SettingsPath == null)
            return SettingsFileName.PathIn(_environment.CurrentFolder);

        return opened.SettingsPath;
    }

    // the repository whose own settings file is read: the one the settings file of the opened folder belongs to
    private static RepositoryLocation RepositoryOf(OpenedFolder opened)
    {
        if(opened == null || opened.SettingsPath == null)
            return null;

        return opened.Repository;
    }

    private ExitCode RunSubcommand(RulesArguments arguments, string settingsPath, RepositoryLocation repository)
    {
        var output = _environment.Output;
        var subcommand = arguments.Subcommand;

        if(subcommand == "list")
            return new RulesListCommand(_ruleService, output, settingsPath).Run();

        if(subcommand == "enable")
            return new RulesEnableCommand(_ruleService, output, settingsPath, arguments).Run(true);

        if(subcommand == "disable")
            return new RulesEnableCommand(_ruleService, output, settingsPath, arguments).Run(false);

        if(subcommand == "severity")
            return new RulesSeverityCommand(_ruleService, output, settingsPath, arguments).Run();

        if(subcommand == "add")
            return new RulesAddCommand(_ruleService, output, settingsPath, arguments).Run();

        if(subcommand == "copy")
            return new RulesCopyCommand(_ruleService, output, settingsPath, arguments).Run();

        if(subcommand == "set")
            return new RulesSetCommand(_ruleService, output, settingsPath, arguments).Run();

        if(subcommand == "remove")
            return new RulesRemoveCommand(_ruleService, output, settingsPath, arguments.RuleId).Run();

        if(subcommand == "try")
            return new RulesTryCommand(_ruleService, _environment, settingsPath, arguments) { Repository = repository, OpenFolder = _openFolder }.Run();

        if(subcommand == "show")
            return new RulesShowCommand(_ruleService, _environment, settingsPath, arguments).Run();

        return Fail($"rules {subcommand} is not a command." + Environment.NewLine + UsageText.Text);
    }

    private ExitCode Fail(string message)
    {
        _environment.Error.WriteLine(message);
        return ExitCode.BadSettingsOrUsage;
    }
}