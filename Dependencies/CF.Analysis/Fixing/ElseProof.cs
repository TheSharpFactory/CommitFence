using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The fourth proof: every else of the text belongs to the same if as before. The if statements of the two texts are paired
/// by their order, and each pair must have an else together or none.
/// </summary>
internal static class ElseProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var before = IfsOf(input.Original.Tree);
        var after = IfsOf(input.Fixed.Tree);

        if(before.Count != after.Count)
            return RunReasons.CodeChanged("the number of if statements changed");

        for(var i = 0; i < before.Count; i++)
        {
            if((before[i].Else != null) != (after[i].Else != null))
                return RunReasons.CodeChanged("an else of the if at line " + input.Original.LineOf(before[i].SpanStart) + " belongs to another if");
        }

        return null;
    }

    private static List<IfStatementSyntax> IfsOf(SyntaxTree tree)
    {
        var ifs = new List<IfStatementSyntax>();

        foreach(var node in tree.GetRoot().DescendantNodes())
        {
            if(node is IfStatementSyntax ifStatement)
                ifs.Add(ifStatement);
        }

        return ifs;
    }
}