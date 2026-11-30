using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;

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
    /// The ways a build compiles the file; empty when the file is read as it is written.
    /// </summary>
    public IReadOnlyList<FileReading> Readings { get; init; } = Array.Empty<FileReading>();

    /// <summary>
    /// Whether the review makes no build, so that a language that can judge code from the file alone does so.
    /// </summary>
    public bool WithoutBuild { get; init; }

    /// <summary>
    /// The text the review is about, when the file in the working folder is not that text: what git holds for the file in
    /// the tree under review. Nothing when the file is read from <see cref="ReadPath" />.
    /// </summary>
    public string TextFromGit { get; init; }

    /// <summary>
    /// The same file for a review that makes no build.
    /// </summary>
    /// <returns>A copy of the file with <see cref="WithoutBuild" /> set.</returns>
    internal FileToReview ForReviewWithoutBuild()
    {
        return new FileToReview(ReportedPath, ReadPath) { Change = Change, Readings = Readings, WithoutBuild = true, TextFromGit = TextFromGit };
    }
}