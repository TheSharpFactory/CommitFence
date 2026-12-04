using System;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Walks a text that is held in memory, with the walker a review uses.
/// </summary>
internal static class FixWalker
{
    private static string ProjectName { get; } = "Analysis";

    /// <summary>
    /// Reads the text as a review reads a file or a fragment: the same compilation, with the global usings of the file's
    /// project, and the same walk. Nothing is read from disk and nothing is written.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">Whether it is read as a file or as a script.</param>
    /// <param name="input">What the fix is asked.</param>
    public static FixWalk Walk(string text, SourceCodeKind kind, FixInput input)
    {
        var source = new ProjectSource
        {
            Name = ProjectName,
            Files = Array.Empty<string>(),
            Fragment = text,
            FragmentKind = kind,
            References = ReferenceAssemblies.Installed(),
            Symbols = CodeAnalyzer.Symbols,
            GlobalUsings = input.GlobalUsings
        };

        using(var analysis = new ProjectAnalysis(source))
        {
            var model = analysis.ModelOf(analysis.FragmentFile);
            var walked = FileWalking.Walk(model, RequestOf(input));

            return new FixWalk(text, model.SyntaxTree, walked, model);
        }
    }

    private static FileWalk RequestOf(FixInput input)
    {
        if(input.FilePath == null)
            return new FileWalk { Path = null, NamedPath = null, JoinsConstFields = false };

        return new FileWalk
        {
            Path = input.FilePath,
            NamedPath = input.FilePath.Replace('\\', '/'),
            ProjectFolder = input.ProjectFolder,
            JoinsConstFields = false
        };
    }
}