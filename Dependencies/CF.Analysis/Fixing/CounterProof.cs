using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the name of a loop counter: the new name is not declared in the original text where the loop can see it or inside
/// the loop; after the fix, every place that bound to the counter binds to the renamed counter, and every other name in the loop
/// binds to the same symbol as before. A local or a parameter, which has no documentation id,
/// is the same when it is declared at the same place of the text, moved from the original to the fixed text.
/// </summary>
internal static class CounterProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    /// <param name="place">The place the writer wrote.</param>
    public static string Check(ProofInput input, TakenPlace place)
    {
        var line = input.Original.LineOf(place.OriginalStart);
        var before = LoopAt(input.Original.Tree.GetRoot(), place.OriginalStart);
        var after = LoopAt(input.Fixed.Tree.GetRoot(), input.Context.Trail.ToNow(place.OriginalStart));

        if(before == null || after == null)
            return RunReasons.CodeChanged("the loop at line " + line + " cannot be found again");

        var counterBefore = Declared(input.Original.Model, before);
        var counterAfter = Declared(input.Fixed.Model, after);

        if(counterBefore == null || counterAfter == null)
            return RunReasons.CodeChanged("the counter of the loop at line " + line + " cannot be found again");

        if(string.CompareOrdinal(counterBefore.Name, counterAfter.Name) != 0 && LoopDeclarations.IsDeclaredAround(input.Original.Model, before, counterAfter.Name))
            return RunReasons.CodeChanged("the counter of the loop at line " + line + " would be called " + RunReasons.Quoted(counterAfter.Name) + ", a name already declared where the loop can see it or inside it");

        foreach(var node in before.DescendantNodes())
        {
            if(!(node is SimpleNameSyntax name))
                continue;

            var reason = CheckName(input, name, counterBefore, counterAfter);

            if(reason != null)
                return reason;
        }

        return null;
    }

    private static string CheckName(ProofInput input, SimpleNameSyntax name, ISymbol counterBefore, ISymbol counterAfter)
    {
        var line = input.Original.LineOf(name.SpanStart);
        var quoted = RunReasons.Quoted(name.Identifier.Text);
        var after = NameSpots.After(input.Fixed.Tree.GetRoot(), input.Context.Trail.ToNow(name.SpanStart));

        if(after == null)
            return RunReasons.CodeChanged("the name " + quoted + " at line " + line + " cannot be found again");

        var symbolBefore = SymbolIdentity.BoundTo(input.Original.Model, name);
        var symbolAfter = SymbolIdentity.BoundTo(input.Fixed.Model, after);

        if(symbolBefore == null && symbolAfter == null)
            return null;

        if(symbolAfter == null)
            return RunReasons.CodeChanged("the name " + quoted + " at line " + line + " cannot be resolved");

        if(symbolBefore == null)
            return RunReasons.CodeChanged("the name " + quoted + " at line " + line + " would mean something else");

        if(SymbolEqualityComparer.Default.Equals(symbolBefore, counterBefore))
            return SymbolEqualityComparer.Default.Equals(symbolAfter, counterAfter) ? null : RunReasons.CodeChanged("the name " + quoted + " at line " + line + " would mean something else");

        if(!SymbolIdentity.AreSameAt(symbolBefore, symbolAfter, input.Context.Trail))
            return RunReasons.CodeChanged("the name " + quoted + " at line " + line + " would mean something else");

        return null;
    }

    private static ISymbol Declared(SemanticModel model, ForStatementSyntax loop)
    {
        var declarator = CounterSpot.DeclaratorOf(loop);

        if(declarator == null)
            return null;

        return model.GetDeclaredSymbol(declarator);
    }

    // The for loop whose for keyword is at the position.
    private static ForStatementSyntax LoopAt(SyntaxNode root, int position)
    {
        if(position < 0 || position >= root.FullSpan.End)
            return null;

        var token = root.FindToken(position);

        if(token.SpanStart != position || !token.IsKind(SyntaxKind.ForKeyword))
            return null;

        return token.Parent as ForStatementSyntax;
    }
}