using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Rules;

/// <summary>
/// What the analysis of a folder gives back: the findings, and the files of code it read to find them.
/// </summary>
public sealed class FolderAnalysis
{
    /// <summary>
    /// Creates the answer of the analysis of a folder.
    /// </summary>
    /// <param name="findings">The findings; the file of a finding is the full path.</param>
    /// <param name="filesRead">The full path of each file of code the analysis read.</param>
    public FolderAnalysis(IReadOnlyList<Finding> findings, IReadOnlyList<string> filesRead)
    {
        Findings = findings;
        FilesRead = filesRead;
    }

    /// <summary>The findings; the file of a finding is the full path.</summary>
    public IReadOnlyList<Finding> Findings { get; }

    /// <summary>The full path of each file of code the analysis read, as the disk spells it, in ordinal order.</summary>
    public IReadOnlyList<string> FilesRead { get; }
}