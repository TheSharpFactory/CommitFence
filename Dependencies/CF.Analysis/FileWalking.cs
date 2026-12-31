using System.Globalization;
using CF.Analysis.Reader;
using CF.Core.Code;
using Microsoft.CodeAnalysis;

namespace CF.Analysis;

/// <summary>
/// Reads the artifacts of one file with the one walker, given what the compiler says of the file.
/// </summary>
internal static class FileWalking
{
    private static string LanguageId { get; } = "csharp";

    /// <summary>
    /// Walks the syntax tree of the model once.
    /// </summary>
    /// <param name="model">What the compiler says of the file.</param>
    /// <param name="request">Which file it is and how its const fields are answered.</param>
    /// <returns>The artifacts of the file, with their shape properties and their meaning properties, and the usage artifacts.</returns>
    public static WalkedFile Walk(SemanticModel model, FileWalk request)
    {
        var walker = new ArtifactWalker(new WalkRequest
        {
            File = new CodeFile(request.Path, LanguageId, string.Empty),
            Lines = new SourceLines(model.SyntaxTree),
            Model = model,
            NamedPath = request.NamedPath,
            ProjectFolder = request.ProjectFolder,
            JoinsConstFields = request.JoinsConstFields
        });

        walker.Visit(model.SyntaxTree.GetRoot());
        walker.AddUsages();

        var walked = new WalkedFile(request.Path, walker);

        if(!request.JoinsConstFields)
            ConstNeeds.AnswerAlone(walked);

        return walked;
    }

    /// <summary>Whether the tree has a syntax error.</summary>
    public static bool HasSyntaxErrors(SyntaxTree tree)
    {
        foreach(var diagnostic in tree.GetDiagnostics())
        {
            if(diagnostic.Severity == DiagnosticSeverity.Error)
                return true;
        }

        return false;
    }

    /// <summary>Throws for the first syntax error of the tree, if it has one.</summary>
    /// <param name="tree">The syntax tree.</param>
    /// <param name="path">The file the tree was read from, which the message names; null when the code has no file.</param>
    /// <exception cref="CodeReadException">The code has a syntax error.</exception>
    public static void RejectSyntaxErrors(SyntaxTree tree, string path)
    {
        foreach(var diagnostic in tree.GetDiagnostics())
        {
            if(diagnostic.Severity != DiagnosticSeverity.Error)
                continue;

            var position = diagnostic.Location.GetLineSpan().StartLinePosition;
            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);

            if(path != null)
                message = path + ": " + message;

            throw new CodeReadException(message, position.Line + 1, position.Character + 1);
        }
    }
}