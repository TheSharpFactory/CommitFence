using System;
using System.IO;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Tries a rule on the code of a file, or of standard input, and prints one line for each artifact of the rule's type.
/// With the repository's own settings file, a file is named by the path git knows, also from a folder reached through a link.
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

    /// <summary>
    /// The repository whose own settings file is read; nothing when the settings file was named or there is no repository.
    /// </summary>
    public RepositoryLocation Repository { get; init; }

    /// <summary>
    /// Opens a folder, to know the repository of the file a rule is tried on; nothing when no folder can be opened.
    /// </summary>
    public Func<string, OpenedFolder> OpenFolder { get; init; }

    public ExitCode Run()
    {
        if(_file == null)
            return Report(_ruleService.TryRuleOnCode(_settingsPath, _ruleId, _input.ReadToEnd()), StandardInputName);

        var file = FileToTry();
        var result = _ruleService.TryRuleOnFile(_settingsPath, _ruleId, file, RepositoryFolderOf(file));

        // the trial names the file it judged: the real one, when the file was named through a link
        return Report(result, result.File == null ? ReportedPath(file) : result.File);
    }

    private ExitCode Report(RuleTryResult result, string name)
    {
        Print(result, name);

        return result.Status == TryStatus.Tried ? ExitCode.Passed : ExitCode.Incomplete;
    }

    // a file of the repository is named from its top folder by the path git knows, as the current folder may be reached through a link
    private string FileToTry()
    {
        var full = Path.GetFullPath(_file, _currentFolder);

        if(Repository == null)
            return full;

        var path = Repository.PathOf(full);

        if(path.Length == 0 || LeavesRepository(path))
            return full;

        return Path.GetFullPath(path, Repository.WorkFolder);
    }

    // the repository the file is in, whose folder the reading of the file's project never goes above
    private string RepositoryFolderOf(string file)
    {
        var opened = OpenFolder == null ? null : OpenFolder(Path.GetDirectoryName(file));

        if(opened == null || opened.Repository == null)
            return null;

        return opened.Repository.WorkFolder;
    }

    private static bool LeavesRepository(string path)
    {
        return string.Equals(path, "..", StringComparison.Ordinal) || path.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(path);
    }

    private string ReportedPath(string full)
    {
        var repositoryFolder = Path.GetDirectoryName(_settingsPath);

        if(repositoryFolder == null)
            repositoryFolder = _currentFolder;

        return Path.GetRelativePath(repositoryFolder, full).Replace('\\', '/');
    }

    private void Print(RuleTryResult result, string name)
    {
        PrintOutcome(result, name);

        foreach(var note in result.Notes)
        {
            _output.WriteLine(note);
        }
    }

    private void PrintOutcome(RuleTryResult result, string name)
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