using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// What is written at a place of a usage: a type that C# writes in two ways, and the other way it can be written there, or
/// the reason it cannot be changed.
/// </summary>
internal sealed class UsageNameSpot
{
    private UsageNameSpot(SyntaxNode whole, string other)
    {
        Whole = whole;
        Other = other;
    }

    private UsageNameSpot(string reason)
    {
        Reason = reason;
    }

    /// <summary>The name as written, with the qualification before it; nothing when there is a reason.</summary>
    public SyntaxNode Whole { get; }

    /// <summary>The other name of the type that the place can be written with; nothing when there is a reason.</summary>
    public string Other { get; }

    /// <summary>Why the place is left alone, in plain words; nothing when it can be written.</summary>
    public string Reason { get; }

    /// <summary>Whether the place can be written with the other name.</summary>
    public bool IsOpen
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>Reads what is written at the place.</summary>
    /// <param name="place">The place of a usage.</param>
    public static UsageNameSpot Read(Place place)
    {
        var node = place.Node;
        var model = place.Model;

        if(model == null || !(node is SimpleNameSyntax || node is PredefinedTypeSyntax))
            return new UsageNameSpot(NameReasons.NoOtherName());

        var special = SpecialOf(node);

        if(special == null)
            return new UsageNameSpot(NameReasons.NoOtherName());

        var reason = ReasonAtTheName(model, node, special);

        if(reason != null)
            return new UsageNameSpot(reason);

        var whole = NameSpots.Whole(node);
        var written = NameSpots.WrittenNameOf(node);
        var isKeyword = string.CompareOrdinal(written, special.Keyword) == 0;

        reason = ReasonInTheWhole(model, whole);

        if(reason != null)
            return new UsageNameSpot(reason);

        if(!isKeyword)
            return new UsageNameSpot(whole, special.Keyword);

        reason = ReasonNetNameIsNotHere(model, node, special);

        if(reason != null)
            return new UsageNameSpot(reason);

        return new UsageNameSpot(whole, special.NetName);
    }

    // The type whose keyword or .NET name is what the place writes.
    private static SpecialName SpecialOf(SyntaxNode node)
    {
        var written = NameSpots.WrittenNameOf(node);
        var special = SpecialNames.FindByKeyword(written);

        if(special == null && node is IdentifierNameSyntax)
            special = SpecialNames.FindByNetName(written);

        return special;
    }

    private static string ReasonAtTheName(SemanticModel model, SyntaxNode node, SpecialName special)
    {
        if(node.IsPartOfStructuredTrivia())
            return NameReasons.NameIsInDocumentation();

        if(IsInsideNameof(model, node))
            return NameReasons.NameIsInsideNameof();

        if(node is IdentifierNameSyntax identifier && model.GetAliasInfo(identifier) != null)
            return NameReasons.NameIsAnAlias();

        if(node is PredefinedTypeSyntax)
            return null;

        var symbol = model.GetSymbolInfo(node).Symbol;

        if(symbol == null)
            return NameReasons.NameDoesNotResolve();

        if(string.CompareOrdinal(symbol.GetDocumentationCommentId(), special.DocumentationId) != 0)
            return NameReasons.NoOtherName();

        return null;
    }

    private static bool IsInsideNameof(SemanticModel model, SyntaxNode node)
    {
        foreach(var ancestor in node.Ancestors())
        {
            if(ancestor is InvocationExpressionSyntax call && call.Expression is IdentifierNameSyntax name && string.CompareOrdinal(name.Identifier.Text, "nameof") == 0 && model.GetConstantValue(call).HasValue)
                return true;
        }

        return false;
    }

    private static string ReasonInTheWhole(SemanticModel model, SyntaxNode whole)
    {
        foreach(var trivia in whole.DescendantTrivia(whole.Span))
        {
            if(!trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                return NameReasons.CommentInName();
        }

        var qualifier = QualifierOf(whole);

        if(qualifier != null && !(model.GetSymbolInfo(qualifier).Symbol is INamespaceSymbol))
            return NameReasons.QualifiedByNoNamespace();

        return null;
    }

    // The part that qualifies the name; nothing when the name is written alone.
    private static SyntaxNode QualifierOf(SyntaxNode whole)
    {
        if(whole is QualifiedNameSyntax qualified)
            return qualified.Left;

        if(whole is MemberAccessExpressionSyntax access)
            return access.Expression;

        return null;
    }

    // The .NET name written alone, where the place is, must mean the same type.
    private static string ReasonNetNameIsNotHere(SemanticModel model, SyntaxNode node, SpecialName special)
    {
        var alone = SyntaxFactory.IdentifierName(special.NetName);
        var symbol = model.GetSpeculativeSymbolInfo(node.SpanStart, alone, SpeculativeBindingOption.BindAsTypeOrNamespace).Symbol;

        if(symbol == null)
            return NameReasons.AloneDoesNotResolve(special.NetName);

        if(string.CompareOrdinal(symbol.GetDocumentationCommentId(), special.DocumentationId) != 0 || model.GetSpeculativeAliasInfo(node.SpanStart, alone, SpeculativeBindingOption.BindAsTypeOrNamespace) != null)
            return NameReasons.AloneMeansAnotherType(special.NetName);

        return null;
    }
}