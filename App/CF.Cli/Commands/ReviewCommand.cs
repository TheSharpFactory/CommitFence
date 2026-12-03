using System;
using System.Collections.Generic;
using System.IO;
using CF.Cli.Console;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Reviews the named files and prints the result. The files are reported relative to the folder of the settings file,
/// which is the repository. A path that leaves that folder by its spelling is named by the path git knows when the folder is
/// the top of the repository, so a file named from a folder reached through a link keeps its place in the repository.
/// </summary>
internal sealed class ReviewCommand
{
    private readonly IReviewService _reviewService;
    private readonly string _settingsPath;
    private readonly string _currentFolder;
    private readonly string _repositoryFolder;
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
        _repositoryFolder = options.RepositoryFolder;
        _files = request.Arguments.Files;
        _reportWriter = new ReviewReportWriter(request.Arguments, environment, options);
        _quick = request.Arguments.Quick;
    }

    /// <summary>
    /// What says where the repository of the current folder is; nothing leaves every path as it is spelled.
    /// </summary>
    public IFolderService Folders { get; init; }

    public ExitCode Run()
    {
        var result = _reviewService.ReviewFiles(_settingsPath, FilesToReview(), _quick);

        return _reportWriter.Write(result);
    }

    private List<FileToReview> FilesToReview()
    {
        var files = new List<FileToReview>();
        var leaves = false;

        foreach(var path in _files)
        {
            var file = AsSpelled(path);

            leaves = leaves || LeavesFolder(file.ReportedPath);
            files.Add(file);
        }

        // git is asked only when a path leaves the folder by its spelling: every other path is already the one git knows
        var repository = leaves ? RepositoryAtTheFolder() : null;

        if(repository == null)
            return files;

        var named = new List<FileToReview>(files.Count);

        foreach(var file in files)
        {
            named.Add(LeavesFolder(file.ReportedPath) ? InRepository(file, repository) : file);
        }

        return named;
    }

    private FileToReview AsSpelled(string path)
    {
        var fullPath = Path.GetFullPath(path, _currentFolder);
        var reportedPath = Path.GetRelativePath(_repositoryFolder, fullPath).Replace('\\', '/');

        return new FileToReview(reportedPath, fullPath);
    }

    private FileToReview InRepository(FileToReview file, RepositoryLocation repository)
    {
        var path = repository.PathOf(file.ReadPath);

        if(path.Length == 0 || LeavesFolder(path))
            return file;

        return new FileToReview(path, Path.GetFullPath(path, _repositoryFolder));
    }

    // the repository, when the folder of the settings file is its top folder, whatever spelling reaches it
    private RepositoryLocation RepositoryAtTheFolder()
    {
        if(Folders == null)
            return null;

        var repository = Folders.Open(_currentFolder).Repository;

        if(repository == null || repository.PathOf(_repositoryFolder).Length != 0)
            return null;

        return repository;
    }

    private static bool LeavesFolder(string relativePath)
    {
        return string.Equals(relativePath, "..", StringComparison.Ordinal) || relativePath.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relativePath);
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