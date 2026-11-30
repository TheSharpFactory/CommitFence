using System;
using System.IO;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Tries a rule on the code of a file, or of standard input, and prints one line for each artifact of the rule's type.
/// </summary>
internal sealed class RulesTryCommand
{
    private static string StandardInputName { get; } = "stdin";

    private readonly IRuleService _ruleService;
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly string _settingsPath;
    private readonly string _ruleId;
    private readonly string _file;
    private readonly string _currentFolder;

    public RulesTryCommand(IRuleService ruleService, CommandEnvironment environment, string settingsPath, RulesArguments arguments)
    {
        _ruleService = ruleService;
        _input = environment.Input;
        _output = environment.Output;
        _settingsPath = settingsPath;
        _ruleId = arguments.RuleId;
        _file = arguments.File;
        _currentFolder = environment.CurrentFolder;
    }

    public ExitCode Run()
    {
        var result = _file == null ? _ruleService.TryRuleOnCode(_settingsPath, _ruleId, _input.ReadToEnd()) : _ruleService.TryRuleOnFile(_settingsPath, _ruleId, ReadableFile());

        Print(result, _file == null ? StandardInputName : ReportedPath(_file));

        return result.Status == TryStatus.Tried ? ExitCode.Passed : ExitCode.Incomplete;
    }

    private string ReadableFile()
    {
        var path = Path.GetFullPath(_file, _currentFolder);

        try
        {
            File.OpenRead(path).Dispose();

            return path;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new RuleChangeException($"The file '{_file}' cannot be read: {exception.Message}");
        }
    }

    private string ReportedPath(string file)
    {
        var repositoryFolder = Path.GetDirectoryName(_settingsPath);

        if(repositoryFolder == null)
            repositoryFolder = _currentFolder;

        return Path.GetRelativePath(repositoryFolder, Path.GetFullPath(file, _currentFolder)).Replace('\\', '/');
    }

    private void Print(RuleTryResult result, string name)
    {
        if(result.Status == TryStatus.NeedsFileName)
        {
            _output.WriteLine(result.Reason);
            return;
        }

        if(result.Status == TryStatus.CannotBeTried)
        {
            _output.WriteLine($"{_ruleId}: cannot be tried on sample code: {result.Reason}.");
            return;
        }

        if(result.Status == TryStatus.DoesNotParse)
        {
            _output.WriteLine($"{name}({result.Line},{result.Column}): does not parse: {result.Reason}");
            return;
        }

        PrintVerdicts(result, name);
    }

    private void PrintVerdicts(RuleTryResult result, string name)
    {
        foreach(var verdict in result.Verdicts)
        {
            _output.WriteLine($"{name}({verdict.Span.StartLine},{verdict.Span.StartColumn}): {FormatOutcome(verdict.Outcome)}: {verdict.Reason}");
        }

        if(result.Verdicts.Count == 0)
            _output.WriteLine("No artifact of the rule's type in this code.");

        _output.WriteLine($"{result.Count(TryOutcome.BreaksIt)} breaks it, {result.Count(TryOutcome.FollowsIt)} follows it, {result.Count(TryOutcome.NotCovered)} not covered.");
    }

    private static string FormatOutcome(TryOutcome outcome)
    {
        switch(outcome)
        {
            case TryOutcome.BreaksIt:
                return "breaks it";
            case TryOutcome.FollowsIt:
                return "follows it";
            default:
                return "not covered";
        }
    }
}