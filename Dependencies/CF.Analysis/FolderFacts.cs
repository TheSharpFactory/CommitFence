using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// The facts of the files of one analysis, collected at the same time: each file has its own place in the result, so the
/// order of the result does not depend on the order of the work.
/// </summary>
internal sealed class FolderFacts
{
    private readonly ProjectAnalysis _analysis;
    private readonly IReadOnlyList<string> _paths;
    private readonly AnalyzedFile[] _files;

    public FolderFacts(ProjectAnalysis analysis, IReadOnlyList<string> paths)
    {
        _analysis = analysis;
        _paths = paths;
        _files = new AnalyzedFile[paths.Count];
    }

    /// <summary>The analysed files, in the order of the paths.</summary>
    public IReadOnlyList<AnalyzedFile> Files
    {
        get { return _files; }
    }

    /// <summary>Collects the facts of one file; may run for different files at the same time.</summary>
    /// <param name="index">The place of the file in the paths.</param>
    public void Collect(int index)
    {
        var path = _paths[index];

        _files[index] = new AnalyzedFile(path, _analysis.FactsOf(path));
    }
}