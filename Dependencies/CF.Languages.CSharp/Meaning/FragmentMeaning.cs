using System;
using System.Collections.Generic;
using CF.Analysis;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// What the changed C# files of a review without a build mean: each file's text goes to the analysis library as a
/// fragment of code, and the fact lines it gives are read into the same answers a build's log makes.
/// </summary>
/// <remarks>
/// A file is read on its own. A name that does not resolve, because its type is declared in another file or comes from a
/// package, gives no fact: no gap and no failed build is recorded for it.
/// </remarks>
internal static class FragmentMeaning
{
    // How the analysis library names a fragment in its fact lines, and the assembly it compiles the fragment into.
    private static string FragmentName { get; } = "Fragment.cs";

    private static string FragmentAssembly { get; } = "Analysis";

    private static string LanguageId { get; } = "csharp";

    /// <summary>
    /// The answers for the C# files among these files.
    /// </summary>
    /// <param name="files">The changed files, with their text; a file that is not C# code is left out.</param>
    /// <returns>Complete answers, with the facts of each file under the path of the file.</returns>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine.</exception>
    public static MeaningAnswers Of(IReadOnlyList<CodeFile> files)
    {
        var units = new List<UnitFacts>(files.Count);

        foreach(var file in files)
        {
            if(file.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                units.Add(FactsOf(file));
        }

        return MeaningAnswerBuilder.Build(units, new List<string>(), new List<string>(), new List<string>());
    }

    /// <summary>
    /// The answers that say why the files could not be read.
    /// </summary>
    /// <param name="reason">The sentence that tells why.</param>
    /// <returns>Answers with no facts and one gap.</returns>
    public static MeaningAnswers Missing(string reason)
    {
        return MeaningAnswers.Missing(LanguageId, reason);
    }

    private static UnitFacts FactsOf(CodeFile file)
    {
        var analysed = CodeAnalyzer.AnalyzeFragment(file.Content).Files[0];
        var reader = MeaningFactReader.ForFragment(FragmentName, file.Path);

        return reader.ReadFragment(analysed.Facts, file.Path, FragmentAssembly);
    }
}