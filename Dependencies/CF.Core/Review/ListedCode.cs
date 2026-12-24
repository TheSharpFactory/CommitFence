using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// One file of code that git lists under a folder under review: where it is read from, the path it is reported under and,
/// once it was read, its text.
/// </summary>
internal sealed class ListedCode
{
    public ListedCode(ChangedFile change, ILanguage language, string fullPath)
    {
        Change = change;
        Language = language;
        FullPath = fullPath;
        ReportedPath = change.Path.Replace('\\', '/');
    }

    /// <summary>What git lists: the file with every line touched.</summary>
    public ChangedFile Change { get; }

    /// <summary>The language that owns the file.</summary>
    public ILanguage Language { get; }

    /// <summary>The full path the file is read from.</summary>
    public string FullPath { get; }

    /// <summary>The path in the repository, with forward slashes, that findings and coverage name.</summary>
    public string ReportedPath { get; }

    /// <summary>The text of the file; nothing until it was read.</summary>
    public string Text { get; set; }

    /// <summary>The file's project, when the file is judged on its own; nothing until it was looked for.</summary>
    public ProjectContext Project { get; set; }

    /// <summary>
    /// The file's style checks as they were prepared before the analysis: the checks that judge the file when it is judged
    /// on its own, and why they could not be prepared. Nothing until the file was read.
    /// </summary>
    public CodeAnalysisRequest Prepared { get; set; }

    /// <summary>
    /// The full path of a file, with forward slashes, as a key. The library names a file as the disk spells it and git as
    /// the commit spells it, so keys are compared with <see cref="ProjectFolders.PathComparer" />: without regard to letter
    /// case only where the file system does not tell it apart.
    /// </summary>
    /// <param name="path">A full or relative path.</param>
    /// <returns>The key of the path.</returns>
    public static string KeyOf(string path)
    {
        return Path.GetFullPath(path).Replace('\\', '/');
    }
}