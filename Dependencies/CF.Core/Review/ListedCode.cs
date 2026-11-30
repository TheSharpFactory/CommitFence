using System.IO;
using CF.Core.Changes;
using CF.Core.Code;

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

    /// <summary>The full path of the folder of the file's project, when the file is judged on its own; nothing until it was looked for, and when there is none.</summary>
    public string ProjectFolder { get; set; }

    /// <summary>
    /// The full path of a file as a key that tells the same file apart from the others: forward slashes, and no regard to
    /// letter case, since the library names a file as the disk spells it and git as the commit spells it.
    /// </summary>
    /// <param name="path">A full or relative path.</param>
    /// <returns>The key of the path.</returns>
    public static string KeyOf(string path)
    {
        return Path.GetFullPath(path).Replace('\\', '/').ToUpperInvariant();
    }
}