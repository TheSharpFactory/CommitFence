using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// The first proof: the fixed text parses with no syntax error.
/// </summary>
internal static class SyntaxProof
{
    /// <summary>The reason the text does not pass, or nothing when it does.</summary>
    /// <param name="tree">The syntax tree of the fixed text.</param>
    public static string Check(SyntaxTree tree)
    {
        if(FixParsing.FirstError(tree) == null)
            return null;

        return RunReasons.CodeChanged("the fixed text does not parse");
    }
}