using System;
using System.IO;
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
    private readonly Func<string> _defaultSettingsPath;

    public RulesRunner(IRuleService ruleService, CommandEnvironment environment, Func<string> defaultSettingsPath)
    {
        _ruleService = ruleService;
        _environment = environment;
        _defaultSettingsPath = defaultSettingsPath;
    }

    public ExitCode Run(string[] args)
    {
        var arguments = RulesArguments.Parse(args);

        if(arguments.Error != null)
            return Fail(arguments.Error + Environment.NewLine + UsageText.Text);

        var settingsPath = arguments.SettingsPath == null ? _defaultSettingsPath() : Path.GetFullPath(arguments.SettingsPath, _environment.CurrentFolder);

        try
        {
            return RunSubcommand(arguments, settingsPath);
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

    private ExitCode RunSubcommand(RulesArguments arguments, string settingsPath)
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
            return new RulesTryCommand(_ruleService, _environment, settingsPath, arguments).Run();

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