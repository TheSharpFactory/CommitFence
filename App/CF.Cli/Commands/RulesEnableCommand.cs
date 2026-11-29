using System.IO;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Switches a rule on or off, and says which.
/// </summary>
internal sealed class RulesEnableCommand
{
    private readonly IRuleService _ruleService;
    private readonly TextWriter _output;
    private readonly string _settingsPath;
    private readonly string _ruleId;

    public RulesEnableCommand(IRuleService ruleService, TextWriter output, string settingsPath, RulesArguments arguments)
    {
        _ruleService = ruleService;
        _output = output;
        _settingsPath = settingsPath;
        _ruleId = arguments.RuleId;
    }

    public ExitCode Run(bool enabled)
    {
        _ruleService.SetEnabled(_settingsPath, _ruleId, enabled);
        _output.WriteLine($"{_ruleId} is now {(enabled ? "on" : "off")}.");

        return ExitCode.Passed;
    }
}