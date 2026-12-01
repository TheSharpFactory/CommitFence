using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the plain form of <c>new()</c>: after the fix, the type written in the creation binds to the same type the
/// creation had before.
/// </summary>
internal static class CreationProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    /// <param name="place">The place the plain form wrote.</param>
    public static string Check(ProofInput input, TakenPlace place)
    {
        var line = input.Original.LineOf(place.OriginalStart);
        var before = CreationAt(input.Original.Tree.GetRoot(), place.OriginalStart) as ImplicitObjectCreationExpressionSyntax;

        if(before == null)
            return RunReasons.CodeChanged("the creation at line " + line + " cannot be found again");

        var after = CreationAt(input.Fixed.Tree.GetRoot(), input.Context.Trail.ToNow(place.OriginalStart)) as ObjectCreationExpressionSyntax;

        if(after == null)
            return RunReasons.CodeChanged("the creation at line " + line + " cannot be found again");

        var typeBefore = CreationType.MadeBy(input.Original.Model, before);
        var typeAfter = input.Fixed.Model.GetTypeInfo(after.Type).Type;

        if(typeBefore == null || typeAfter == null || typeAfter.TypeKind == TypeKind.Error)
            return RunReasons.CodeChanged("the type of the creation at line " + line + " cannot be resolved");

        if(!TypeIdentity.AreSame(typeBefore, typeAfter))
            return RunReasons.CodeChanged("the type written for the creation at line " + line + " would mean another type");

        return null;
    }

    private static SyntaxNode CreationAt(SyntaxNode root, int position)
    {
        if(position < 0 || position >= root.FullSpan.End)
            return null;

        var token = root.FindToken(position);

        if(token.SpanStart != position || !token.IsKind(SyntaxKind.NewKeyword))
            return null;

        return token.Parent;
    }
}