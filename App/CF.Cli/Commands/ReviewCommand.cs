using System.Collections.Generic;
using System.IO;
using CF.Cli.Console;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Reviews the named files and prints the result. The files are reported relative to the folder of the settings file,
/// which is the repository.
/// </summary>
internal sealed class ReviewCommand
{
    private readonly IReviewService _reviewService;
    private readonly string _settingsPath;
    private readonly string _currentFolder;
    private readonly IReadOnlyList<string> _files;
    private readonly ReviewReportWriter _reportWriter;
    private readonly bool _quick;

    public ReviewCommand(IReviewService reviewService, CommandEnvironment environment, ReviewCommandRequest request, string version)
    {
        var options = new ReviewReportOptions
        {
            Version = version,
            RepositoryFolder = RepositoryFolderOf(request.SettingsPath, environment.CurrentFolder),
            CountByRule = false
        };

        _reviewService = reviewService;
        _settingsPath = request.SettingsPath;
        _currentFolder = environment.CurrentFolder;
        _files = request.Arguments.Files;
        _reportWriter = new ReviewReportWriter(request.Arguments, environment, options);
        _quick = request.Arguments.Quick;
    }

    public ExitCode Run()
    {
        var result = _reviewService.ReviewFiles(_settingsPath, FilesToReview(), _quick);

        return _reportWriter.Write(result);
    }

    private List<FileToReview> FilesToReview()
    {
        var files = new List<FileToReview>();

        foreach(var path in _files)
        {
            files.Add(ToFileToReview(path));
        }

        return files;
    }

    private FileToReview ToFileToReview(string path)
    {
        var fullPath = Path.GetFullPath(path, _currentFolder);
        var repositoryFolder = RepositoryFolderOf(_settingsPath, _currentFolder);
        var reportedPath = Path.GetRelativePath(repositoryFolder, fullPath).Replace('\\', '/');

        return new FileToReview(reportedPath, fullPath);
    }

    // The repository is the folder of the settings file; a settings path with no folder leaves the current folder.
    private static string RepositoryFolderOf(string settingsPath, string currentFolder)
    {
        var folder = Path.GetDirectoryName(settingsPath);

        if(folder == null)
            return currentFolder;

        return folder;
    }
}