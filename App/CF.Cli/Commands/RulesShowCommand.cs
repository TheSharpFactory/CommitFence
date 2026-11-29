using System.IO;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Prints one rule of the settings file in full.
/// </summary>
internal sealed class RulesShowCommand
{
    private readonly IRuleService _ruleService;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly string _settingsPath;
    private readonly string _ruleId;

    public RulesShowCommand(IRuleService ruleService, CommandEnvironment environment, string settingsPath, RulesArguments arguments)
    {
        _ruleService = ruleService;
        _output = environment.Output;
        _error = environment.Error;
        _settingsPath = settingsPath;
        _ruleId = arguments.RuleId;
    }

    public ExitCode Run()
    {
        var rule = _ruleService.ShowRule(_settingsPath, _ruleId);

        if(rule == null)
            return ShowFileRule();

        _output.WriteLine(RuleTextFormatter.FormatDetail(rule));
        if(rule.SharedFrom != null)
            _output.WriteLine($"  {"from:",-9} {rule.SharedFrom} (a shared rule file: change it there, or copy it to a rule of your own)");

        return ExitCode.Passed;
    }

    private ExitCode ShowFileRule()
    {
        var fileRule = _ruleService.ShowFileRule(_settingsPath, _ruleId);

        if(fileRule == null)
        {
            _error.WriteLine($"The settings file has no rule '{_ruleId}'.");
            return ExitCode.BadSettingsOrUsage;
        }

        _output.WriteLine(FileRuleTextFormatter.FormatDetail(fileRule));
        return ExitCode.Passed;
    }
}