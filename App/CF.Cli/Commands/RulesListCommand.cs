using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Prints one line for each rule of the settings file, marking each shared rule with its file, then a line for each note
/// the merge of shared and own rules made, then the rules the repository's own files set.
/// </summary>
internal sealed class RulesListCommand
{
    private readonly IRuleService _ruleService;
    private readonly TextWriter _output;
    private readonly string _settingsPath;

    public RulesListCommand(IRuleService ruleService, TextWriter output, string settingsPath)
    {
        _ruleService = ruleService;
        _output = output;
        _settingsPath = settingsPath;
    }

    public ExitCode Run()
    {
        var settings = _ruleService.ReadSettings(_settingsPath);
        var fileListings = _ruleService.ListFileRules(_settingsPath);

        WriteTeamRules(settings.Rules);
        foreach(var note in settings.Notes)
        {
            _output.WriteLine("note: " + note);
        }

        foreach(var listing in fileListings)
        {
            foreach(var line in FileRuleTextFormatter.FormatListing(listing))
            {
                _output.WriteLine(line);
            }
        }

        return ExitCode.Passed;
    }

    private void WriteTeamRules(IReadOnlyList<RuleDefinition> rules)
    {
        if(rules.Count == 0)
            _output.WriteLine("The settings file has no rules.");

        var idWidth = 0;

        foreach(var rule in rules)
        {
            idWidth = Math.Max(idWidth, rule.Id.Length);
        }

        foreach(var rule in rules)
        {
            _output.WriteLine(RuleTextFormatter.FormatListLine(rule, idWidth) + (rule.SharedFrom == null ? string.Empty : "  (from " + rule.SharedFrom + ")"));
        }
    }
}