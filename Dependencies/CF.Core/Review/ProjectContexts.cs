using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// The projects of one review in one language and one store, each read once by the language's analysis: the project of a
/// file, or of a folder, with what its build adds to the code and what could not be told.
/// </summary>
internal sealed class ProjectContexts
{
    private static string NoProjectPrefix { get; } = "?";

    private readonly ProjectFolders _folders;
    private readonly ICodeAnalysis _analysis;
    private readonly Dictionary<string, ProjectContext> _read;

    public ProjectContexts(ProjectFolders folders, ICodeAnalysis analysis)
    {
        _folders = folders;
        _analysis = analysis;
        _read = new Dictionary<string, ProjectContext>(ProjectFolders.PathComparer());
    }

    /// <summary>
    /// The project of a file: the nearest project file between the file and the repository's folder, read with the shared
    /// build files nearest to it.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The project; one with no folder when the file has no project.</returns>
    public ProjectContext ForFile(string repositoryFolder, string file)
    {
        var projectFolder = _folders.Find(repositoryFolder, file);

        return Read(repositoryFolder, projectFolder, Path.GetDirectoryName(Path.GetFullPath(file)));
    }

    /// <summary>
    /// The project of a folder: the nearest project file at or above the folder, up to the repository's folder.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="folder">The full path of the folder.</param>
    /// <returns>The project; one with no folder, read from the shared build files alone, when the folder has no project.</returns>
    public ProjectContext ForFolder(string repositoryFolder, string folder)
    {
        var projectFolder = _folders.FindForFolder(repositoryFolder, folder);

        return Read(repositoryFolder, projectFolder, Path.GetFullPath(folder));
    }

    /// <summary>
    /// The nearest files at or above a folder, up to the repository's folder, that the build of every project below them
    /// reads: a project inside the folder reads them when the folder holds no nearer ones.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="folder">The full path of the folder, where the search starts.</param>
    /// <returns>The texts; empty when there are none.</returns>
    public IReadOnlyList<ProjectFileText> SharedFilesFor(string repositoryFolder, string folder)
    {
        return _folders.TextsOf(repositoryFolder, null, Path.GetFullPath(folder));
    }

    private ProjectContext Read(string repositoryFolder, string projectFolder, string codeFolder)
    {
        var key = projectFolder == null ? NoProjectPrefix + Path.TrimEndingDirectorySeparator(codeFolder) : projectFolder;

        if(_read.TryGetValue(key, out var known))
            return known;

        var texts = _folders.TextsOf(repositoryFolder, projectFolder, codeFolder);
        var project = _analysis.ReadProject(projectFolder, texts);

        _read.Add(key, project);

        return project;
    }
}