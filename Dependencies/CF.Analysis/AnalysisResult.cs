using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// The answer of an analysis: one entry for each file that was analysed.
/// </summary>
public sealed class AnalysisResult
{
    internal AnalysisResult(IReadOnlyList<AnalyzedFile> files)
    {
        Files = files;
    }

    /// <summary>
    /// The analysed files: for a folder, in the ordinal order of their full paths; for a fragment, the one entry.
    /// </summary>
    public IReadOnlyList<AnalyzedFile> Files { get; }
}