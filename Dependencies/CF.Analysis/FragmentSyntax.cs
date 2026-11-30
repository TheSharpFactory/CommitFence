using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis;

/// <summary>
/// Tells what a fragment of code is: a whole file, or a script, which is statements or one member on their own.
/// </summary>
internal static class FragmentSyntax
{
    // the same language version and symbols as the compilation reads with: code the compilation cannot parse must not pass here
    private static readonly CSharpParseOptions _fileOptions = ProjectAnalysis.ParseOptionsOf(CodeAnalyzer.Symbols);
    private static readonly CSharpParseOptions _scriptOptions = _fileOptions.WithKind(SourceCodeKind.Script);

    /// <summary>
    /// What the fragment is, which is how the compilation reads it afterwards.
    /// </summary>
    /// <param name="code">The fragment.</param>
    /// <returns><see cref="SourceCodeKind.Regular" /> when it parses as a file, otherwise <see cref="SourceCodeKind.Script" />.</returns>
    /// <exception cref="CodeReadException">The code parses neither way; the error is the first one of its parse as a file.</exception>
    public static SourceCodeKind KindOf(string code)
    {
        var whole = CSharpSyntaxTree.ParseText(code, _fileOptions);

        if(!FileWalking.HasSyntaxErrors(whole))
            return SourceCodeKind.Regular;

        var part = CSharpSyntaxTree.ParseText(code, _scriptOptions);

        if(FileWalking.HasSyntaxErrors(part))
            FileWalking.RejectSyntaxErrors(whole, null);

        return SourceCodeKind.Script;
    }
}