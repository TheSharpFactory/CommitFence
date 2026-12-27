using System;
using CF.Core.Changes;

namespace CF.Core.Review;

/// <summary>
/// A file a review is asked to look at: the path it is reported under and the place it is read from.
/// </summary>
public sealed class FileToReview
{
    /// <summary>
    /// Creates a file to review.
    /// </summary>
    /// <param name="reportedPath">The path used for findings in the file.</param>
    /// <param name="readPath">The path used to read the file.</param>
    public FileToReview(string reportedPath, string readPath)
    {
        ReportedPath = reportedPath;
        ReadPath = readPath;
    }

    /// <summary>
    /// The path findings are reported under, relative to the repository.
    /// </summary>
    public string ReportedPath { get; }

    /// <summary>
    /// The path the file's text is read from, through the file system port.
    /// </summary>
    public string ReadPath { get; }

    /// <summary>
    /// What the change under review did to the file; null when the review has no change, as for files named on the command
    /// line.
    /// </summary>
    public ChangedFile Change { get; init; }

    /// <summary>
    /// The text the review is about, when the file in the working folder is not that text: what git holds for the file in
    /// the tree under review. Nothing when the file is read from <see cref="ReadPath" />.
    /// </summary>
    public string TextFromGit { get; init; }

    /// <summary>
    /// The text of the file as it was read once from the working folder: the analysis, the allow comments and the quoted
    /// lines all use it, and the file is not opened again. The caller gives it for a review of changes not yet staged; for a
    /// named file the review reads it, and gives it to the analysis only, together with <see cref="IsNamedFile" />. Nothing
    /// for any other review. <see cref="ReadPath" /> stays the file's place, where its project is looked for.
    /// </summary>
    public string TextFromWorkingFolder { get; init; }

    /// <summary>
    /// Whether the file was named for the review, which read it from disk: the review was given no change, no text and no
    /// scope, and is not of a whole folder. The text the review read is then in <see cref="TextFromWorkingFolder" /> and
    /// does not change this. Only then may an analysis reuse what it prepared for an earlier file of the project.
    /// </summary>
    public bool IsNamedFile { get; internal init; }

    /// <summary>
    /// Whether the review was given the file's text, from git or from the working folder, instead of reading it.
    /// </summary>
    internal bool HasTextGiven
    {
        get { return TextFromGit != null || TextFromWorkingFolder != null; }
    }

    /// <summary>
    /// The text the review was given for the file: what git holds, or else what the working folder held when it was read;
    /// nothing when the review reads the file itself.
    /// </summary>
    internal string TextGiven
    {
        get { return TextFromGit != null ? TextFromGit : TextFromWorkingFolder; }
    }

    /// <summary>
    /// A changed file of the working folder whose text the caller has already read once: the review judges that text and
    /// never opens the file.
    /// </summary>
    /// <param name="reportedPath">The path findings are reported under, relative to the repository.</param>
    /// <param name="readPath">The full path of the file in the working folder; the file's project is looked for from it.</param>
    /// <param name="change">What the change not yet staged did to the file: its lines, or the whole file for an addition.</param>
    /// <param name="text">The text read from the working folder.</param>
    /// <returns>The file to review.</returns>
    /// <exception cref="ArgumentNullException">A path, the change or the text is null.</exception>
    public static FileToReview CapturedFromWorkingFolder(string reportedPath, string readPath, ChangedFile change, string text)
    {
        ArgumentNullException.ThrowIfNull(reportedPath);
        ArgumentNullException.ThrowIfNull(readPath);
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(text);

        return new FileToReview(reportedPath, readPath) { Change = change, TextFromWorkingFolder = text };
    }
}