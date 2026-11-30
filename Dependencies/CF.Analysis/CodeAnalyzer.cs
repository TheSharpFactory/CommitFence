using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CF.Analysis;

/// <summary>
/// Reads what C# code means, with no build and no file written: the code of a folder, or a fragment of code.
/// </summary>
/// <remarks>
/// The code is read against the reference assemblies of the .NET installed on this machine. A name that cannot be
/// resolved, such as a type of a package or code that a generator writes, is skipped: it gives no fact and is no error.
/// </remarks>
public static class CodeAnalyzer
{
    private static IReadOnlyList<string> Symbols { get; } = new string[] { "TRACE", "DEBUG" };

    private static string ProjectName { get; } = "Analysis";

    /// <summary>
    /// Analyses every C# file under a folder as one unit; the files are read from disk, in parallel.
    /// </summary>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <returns>The facts of each file, in the ordinal order of the full paths.</returns>
    /// <exception cref="ArgumentNullException">The folder is null.</exception>
    /// <exception cref="System.IO.DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static AnalysisResult AnalyzeFolder(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        var paths = SourceFolder.FilesUnder(folder);
        var source = SourceOf(ProjectName, paths, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var collected = new FolderFacts(analysis, paths);

            Parallel.For(0, paths.Count, collected.Collect);

            return new AnalysisResult(collected.Files);
        }
    }

    /// <summary>
    /// Analyses one piece of C# text as one unit of one file.
    /// </summary>
    /// <param name="code">The code; it need not compile on its own.</param>
    /// <returns>The one analysed file, whose path is null.</returns>
    /// <exception cref="ArgumentNullException">The code is null.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static AnalysisResult AnalyzeFragment(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        var source = SourceOf(ProjectName, Array.Empty<string>(), code);

        using(var analysis = new ProjectAnalysis(source))
        {
            var facts = analysis.FactsOf(analysis.FragmentFile);
            var file = new AnalyzedFile(null, facts);

            return new AnalysisResult(new AnalyzedFile[] { file });
        }
    }

    private static ProjectSource SourceOf(string name, IReadOnlyList<string> files, string fragment)
    {
        return new ProjectSource
        {
            Name = name,
            Files = files,
            Fragment = fragment,
            References = ReferenceAssemblies.Installed(),
            Symbols = Symbols
        };
    }
}