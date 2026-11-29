using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>A language of this build with its file endings and the files of it in the last commit.</summary>
public sealed record LanguageReport
{
    /// <summary>Creates a language report.</summary>
    /// <param name="name">The language name shown to people.</param>
    /// <param name="fileEndings">The file extensions owned by the language.</param>
    /// <param name="fileCount">The number of matching files, or null when unavailable.</param>
    /// <param name="fullReviewNote">The explanation of how a full review handles these files, or null.</param>
    public LanguageReport(string name, IReadOnlyList<string> fileEndings, int? fileCount, string fullReviewNote)
    {
        Name = name;
        FileEndings = fileEndings;
        FileCount = fileCount;
        FullReviewNote = fullReviewNote;
    }

    /// <summary>The language name shown to people.</summary>
    public string Name { get; init; }

    /// <summary>The file extensions owned by the language.</summary>
    public IReadOnlyList<string> FileEndings { get; init; }

    /// <summary>The number of matching files, or null when unavailable.</summary>
    public int? FileCount { get; init; }

    /// <summary>The explanation of how a full review handles these files, or null.</summary>
    public string FullReviewNote { get; init; }
}