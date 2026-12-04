using System;
using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Rules;

/// <summary>
/// What the analysis of a folder gives back: the findings, the files of code it read to find them, and what it could not
/// tell of the projects it read itself.
/// </summary>
public sealed class FolderAnalysis
{
    /// <summary>
    /// Creates the answer of the analysis of a folder.
    /// </summary>
    /// <param name="findings">The findings; the file of a finding is the full path.</param>
    /// <param name="filesRead">The full path of each file of code the analysis read.</param>
    /// <param name="notes">What the analysis could not tell of the projects it read itself inside the folder; null for nothing.</param>
    public FolderAnalysis(IReadOnlyList<Finding> findings, IReadOnlyList<string> filesRead, IReadOnlyList<ProjectNote> notes)
    {
        Findings = findings;
        FilesRead = filesRead;
        Notes = notes == null ? Array.Empty<ProjectNote>() : notes;
    }

    /// <summary>The findings; the file of a finding is the full path.</summary>
    public IReadOnlyList<Finding> Findings { get; }

    /// <summary>The full path of each file of code the analysis read, as the disk spells it, in ordinal order.</summary>
    public IReadOnlyList<string> FilesRead { get; }

    /// <summary>What the analysis could not tell of the projects it read itself inside the folder, each once.</summary>
    public IReadOnlyList<ProjectNote> Notes { get; }
}