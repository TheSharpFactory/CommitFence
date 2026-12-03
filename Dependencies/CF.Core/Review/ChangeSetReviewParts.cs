using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What a review of one change set works with: the languages, the settings, the reader of files, git and the file system.
/// </summary>
public sealed class ChangeSetReviewParts
{
    /// <summary>Every language the product can review.</summary>
    public IReadOnlyList<ILanguage> Languages { get; init; }

    /// <summary>Reads the settings of a tree under review.</summary>
    public SettingsInTree Settings { get; init; }

    /// <summary>Reviews one file against the rules that read its text.</summary>
    public FileReviewer FileReviewer { get; init; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; init; }

    /// <summary>
    /// Says which files lie behind a symbolic link or a junction; without it, no file is taken for one.
    /// </summary>
    public IFileSystem FileSystem { get; init; }
}