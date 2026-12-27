using System.Collections.Generic;
using System.Globalization;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Reader;

/// <summary>
/// Reads C# source into artifacts with the parser alone: no build, no project, no meaning. Code switched by #if is read
/// with no symbols defined.
/// </summary>
public static class CSharpSyntaxReader
{
    private static readonly CSharpParseOptions _plainOptions = new CSharpParseOptions(LanguageVersion.Latest);

    /// <summary>Reads a C# source file into its artifacts.</summary>
    /// <param name="file">The file, with its path and its text.</param>
    /// <returns>The artifacts found in the source file.</returns>
    /// <exception cref="CodeReadException">The file has a syntax error; the first one is reported.</exception>
    public static IReadOnlyList<Artifact> Read(CodeFile file)
    {
        var tree = CSharpSyntaxTree.ParseText(file.Content, _plainOptions, file.Path);

        RejectSyntaxErrors(tree);

        return WalkArtifacts(file, tree);
    }

    private static IReadOnlyList<Artifact> WalkArtifacts(CodeFile file, SyntaxTree tree)
    {
        var walker = new ArtifactWalker(file, new SourceLines(tree));

        walker.Visit(tree.GetRoot());
        return walker.Artifacts;
    }

    private static void RejectSyntaxErrors(SyntaxTree tree)
    {
        var error = (Diagnostic)null;

        foreach(var diagnostic in tree.GetDiagnostics())
        {
            if(diagnostic.Severity == DiagnosticSeverity.Error)
            {
                error = diagnostic;
                break;
            }
        }

        if(error == null)
            return;

        var position = error.Location.GetLineSpan().StartLinePosition;
        var message = error.GetMessage(CultureInfo.InvariantCulture);

        throw new CodeReadException(message, position.Line + 1, position.Character + 1);
    }
}