using System;
using System.IO;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// The style checks of one review for one language, one store and one repository folder: the .editorconfig files the
/// store holds are read and parsed once, and each source file is given those of its own folder chain.
/// </summary>
internal sealed class ReviewStyles
{
    private readonly EditorConfigFiles _files;
    private readonly IEditorConfigReview _review;

    /// <summary>
    /// Starts with nothing read.
    /// </summary>
    /// <param name="store">Where the review reads its files.</param>
    /// <param name="analysis">The analysis that checks the style.</param>
    /// <param name="repositoryFolder">The full path of the repository's folder: nothing above it is read.</param>
    public ReviewStyles(IProjectFileStore store, IEditorConfigAnalysis analysis, string repositoryFolder)
    {
        _files = new EditorConfigFiles(store, repositoryFolder, analysis.IsEditorConfigRoot);
        _review = analysis.CreateEditorConfigReview(repositoryFolder);
    }

    /// <summary>
    /// A source file's full path with the repository's folder spelled as given: the .editorconfig paths start so, and
    /// their sections match only a source path that starts the same way, letter case included.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder.</param>
    /// <param name="path">The source file's path; what is below the repository's folder keeps its spelling.</param>
    /// <returns>The path; only made full when the file is not below the repository's folder.</returns>
    public static string SourcePath(string repositoryFolder, string path)
    {
        var root = Path.GetFullPath(repositoryFolder);
        var full = Path.GetFullPath(path);

        if(!Path.EndsInDirectorySeparator(root))
            root += Path.DirectorySeparatorChar;

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if(!full.StartsWith(root, comparison))
            return full;

        return string.Concat(root, full.AsSpan(root.Length));
    }

    /// <summary>
    /// Takes the .editorconfig files of a source file before it is analyzed.
    /// </summary>
    /// <param name="sourcePath">The file's path as <see cref="SourcePath" /> spells it.</param>
    /// <returns>The review that analyzes the file.</returns>
    /// <exception cref="AnalysisNotReadyException">A file cannot be read, or a line that decides a check cannot be read.</exception>
    public IEditorConfigReview Prepare(string sourcePath)
    {
        _review.Prepare(sourcePath, _files.ForFile(sourcePath));

        return _review;
    }
}