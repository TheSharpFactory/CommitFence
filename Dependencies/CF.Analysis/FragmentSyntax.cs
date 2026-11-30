using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis;

/// <summary>
/// Tells whether a fragment of code can be read at all: as a file, or as a script, which is statements or one member on
/// their own.
/// </summary>
internal static class FragmentSyntax
{
    // the same language version and symbols as the compilation reads with: code the compilation cannot parse must not pass here
    private static readonly CSharpParseOptions _fileOptions = ProjectAnalysis.ParseOptionsOf(CodeAnalyzer.Symbols);
    private static readonly CSharpParseOptions _scriptOptions = _fileOptions.WithKind(SourceCodeKind.Script);

    /// <summary>
    /// Throws unless the code parses as a file or as a script.
    /// </summary>
    /// <param name="code">The fragment.</param>
    /// <exception cref="CodeReadException">The code parses neither way; the error is the first one of its parse as a file.</exception>
    public static void Check(string code)
    {
        var whole = CSharpSyntaxTree.ParseText(code, _fileOptions);

        if(!FileWalking.HasSyntaxErrors(whole))
            return;

        var part = CSharpSyntaxTree.ParseText(code, _scriptOptions);

        if(FileWalking.HasSyntaxErrors(part))
            FileWalking.RejectSyntaxErrors(whole, null);
    }
}