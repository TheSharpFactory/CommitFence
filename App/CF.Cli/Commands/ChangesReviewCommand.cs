using System;
using System.IO;
using CF.Cli.Console;
using CF.Core.Changes;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Reviews what a push, the staged content, the unstaged changes of the working folder or a range changes, or the whole of a
/// folder, and prints the result. Each mode is routed to its own scope by name, so a mode added later never falls into another. The
/// first line says which version ran and from which folder.
/// </summary>
internal sealed class ChangesReviewCommand
{
    private readonly IProductInfoService _productInfo;
    private readonly IReviewService _reviewService;
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly string _currentFolder;
    private readonly string _programFolder;
    private readonly string _settingsPath;
    private readonly ReviewArguments _arguments;
    private readonly CommandEnvironment _environment;

    public ChangesReviewCommand(IProductInfoService productInfo, IReviewService reviewService, CommandEnvironment environment, ReviewCommandRequest request)
    {
        _productInfo = productInfo;
        _reviewService = reviewService;
        _input = environment.Input;
        _output = environment.Output;
        _error = environment.Error;
        _currentFolder = environment.CurrentFolder;
        _programFolder = environment.ProgramFolder;
        _settingsPath = request.SettingsPath;
        _arguments = request.Arguments;
        _environment = environment;
    }

    public ExitCode Run()
    {
        if(!_arguments.ReplacesConsoleText)
            _output.WriteLine($"{_productInfo.Name} {_productInfo.Version} ({_programFolder})");

        var scope = CreateScope();

        if(scope == null)
            return ExitCode.BadSettingsOrUsage;

        var result = _reviewService.ReviewChanges(_currentFolder, scope, _settingsPath);

        return Report(result);
    }

    private ExitCode Report(ReviewResult result)
    {
        var options = new ReviewReportOptions
        {
            Version = _arguments.AsSarif ? _productInfo.Version : string.Empty,
            RepositoryFolder = _currentFolder,
            CountByRule = _arguments.Mode == ReviewMode.All
        };

        return new ReviewReportWriter(_arguments, _environment, options).Write(result);
    }

    private ReviewScope CreateScope()
    {
        switch(_arguments.Mode)
        {
            case ReviewMode.Hook:
                return ReviewScope.ForPush(_arguments.RemoteName, _arguments.RemoteUrl, PushedRefParser.Parse(_input.ReadToEnd()));
            case ReviewMode.Push:
                return FindPushScope();
            case ReviewMode.Staged:
                return ReviewScope.ForStaged(_arguments.Quick);
            case ReviewMode.Unstaged:
                return ReviewScope.ForUnstaged();
            case ReviewMode.All:
                return ReviewScope.ForWholeFolder(_arguments.Target.Length == 0 ? string.Empty : Path.GetFullPath(_arguments.Target, _currentFolder));
            case ReviewMode.Range:
                return ReviewScope.ForRange(_arguments.BaseRevision, _arguments.HeadRevision);
            default:
                throw new InvalidOperationException($"A review of {_arguments.Mode} is not a review of changes.");
        }
    }

    private ReviewScope FindPushScope()
    {
        var answer = _reviewService.FindPushScope(_currentFolder);

        if(!answer.HasPush)
            (_arguments.ReplacesConsoleText ? _error : _output).WriteLine("No push to review: " + answer.Reason);

        return answer.Scope;
    }
}