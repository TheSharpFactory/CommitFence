using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// The projects of one review in one language and one store, each read once by the language's analysis: the project of a
/// file, or of a folder, with what its build adds to the code and what could not be told. The style checks of the review
/// for the language and the store start here too, when <see cref="Store" /> is given.
/// </summary>
internal sealed class ProjectContexts
{
    private static string NoProjectPrefix { get; } = "?";

    private readonly ProjectFolders _folders;
    private readonly ICodeAnalysis _analysis;
    private readonly Dictionary<string, ProjectContext> _read;

    // by the repository folder's path as it is spelled: the paths of its .editorconfig files are spelled so too
    private readonly Dictionary<string, ReviewStyles> _styles = new Dictionary<string, ReviewStyles>(StringComparer.Ordinal);

    public ProjectContexts(ProjectFolders folders, ICodeAnalysis analysis)
    {
        _folders = folders;
        _analysis = analysis;
        _read = new Dictionary<string, ProjectContext>(ProjectFolders.PathComparer());
    }

    /// <summary>
    /// Where the style checks read their .editorconfig files: the store the projects are read from. Nothing for a use
    /// that reads projects alone.
    /// </summary>
    public IProjectFileStore Store { get; init; }

    /// <summary>
    /// Gives the language's style checks the .editorconfig files that apply to a source file, read from the store of the
    /// review. Nothing is read until the first call, and nothing is listed.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder: no file above it is read.</param>
    /// <param name="sourcePath">The file's full path, as <see cref="ReviewStyles.SourcePath" /> spells it.</param>
    /// <returns>The review to analyze the file with; null when the language has no style checks or no <see cref="Store" /> is given.</returns>
    /// <exception cref="AnalysisNotReadyException">A file cannot be read, or a line that decides a check cannot be read.</exception>
    public IEditorConfigReview PrepareStyle(string repositoryFolder, string sourcePath)
    {
        var analysis = _analysis as IEditorConfigAnalysis;

        if(analysis == null || Store == null)
            return null;

        if(!_styles.TryGetValue(repositoryFolder, out var styles))
        {
            styles = new ReviewStyles(Store, analysis, repositoryFolder);
            _styles.Add(repositoryFolder, styles);
        }

        return styles.Prepare(sourcePath);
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