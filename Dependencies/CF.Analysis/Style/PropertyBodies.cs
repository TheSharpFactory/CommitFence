using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the bodies the SDK reports as IDE0025, IDE0026 and IDE0027: the ones of properties, of indexers, and of their
/// accessors and those of events.
/// </summary>
/// <remarks>
/// The member comes first, as in the SDK. A getter that is to become the member's own arrow is not told to change by
/// itself too, whatever is asked of accessors.
/// </remarks>
internal static class PropertyBodies
{
    /// <summary>
    /// Checks one property, indexer or event together with its accessors. An accessor given by itself is passed over, so a
    /// walk can hand in every node and no accessor is told twice.
    /// </summary>
    /// <param name="node">The node; any other kind has nothing to check.</param>
    /// <param name="context">What the file is checked for.</param>
    /// <param name="result">Takes what is found.</param>
    public static void Check(SyntaxNode node, BodyContext context, BodyResult result)
    {
        if(!(node is BasePropertyDeclarationSyntax member))
            return;

        var option = OptionOf(member, context.Options);
        var form = option == null ? PriorityOf(member, context.Options) : option.Choice;
        var body = BodyOf(member);

        if(form.HasValue && BodyConversion.IsDue(member, body, form.Value, context.Project))
        {
            // a check that is turned off still keeps the getter from being told
            if(option != null)
                result.Add(option, BodyConversion.MatchAt(member, body, option));

            return;
        }

        CheckAccessors(member, context, result);
    }

    private static void CheckAccessors(BasePropertyDeclarationSyntax member, BodyContext context, BodyResult result)
    {
        var option = context.Options.Accessors;

        if(option == null || member.AccessorList == null)
            return;

        foreach(var accessor in member.AccessorList.Accessors)
        {
            var body = BodyOf(accessor);

            if(BodyConversion.IsDue(accessor, body, option.Choice, context.Project))
                result.Add(option, BodyConversion.MatchAt(accessor, body, option));
        }
    }

    private static StyleOption OptionOf(BasePropertyDeclarationSyntax member, BodyOptions options)
    {
        if(member is PropertyDeclarationSyntax)
            return options.Properties;

        return member is IndexerDeclarationSyntax ? options.Indexers : null;
    }

    private static StylePreference? PriorityOf(BasePropertyDeclarationSyntax member, BodyOptions options)
    {
        if(member is PropertyDeclarationSyntax)
            return options.PropertyPriority;

        return member is IndexerDeclarationSyntax ? options.IndexerPriority : null;
    }

    /// <summary>
    /// The member's own arrow, or the body of the getter that can become one. Null when there is neither.
    /// </summary>
    private static SyntaxNode BodyOf(BasePropertyDeclarationSyntax member)
    {
        if(member.AccessorList != null)
            return CanBecomeOneArrow(member) ? BodyOf(member.AccessorList.Accessors[0]) : null;

        if(member is PropertyDeclarationSyntax property)
            return property.ExpressionBody;

        return member is IndexerDeclarationSyntax indexer ? indexer.ExpressionBody : null;
    }

    // an arrow has no place for an initial value, a second accessor, or a getter's own attributes and modifiers
    private static bool CanBecomeOneArrow(BasePropertyDeclarationSyntax member)
    {
        if(member is PropertyDeclarationSyntax property && property.Initializer != null)
            return false;

        if(member.AccessorList.Accessors.Count != 1)
            return false;

        var getter = member.AccessorList.Accessors[0];

        return getter.IsKind(SyntaxKind.GetAccessorDeclaration) && getter.AttributeLists.Count == 0 && getter.Modifiers.Count == 0;
    }

    private static SyntaxNode BodyOf(AccessorDeclarationSyntax accessor)
    {
        return accessor.Body != null ? accessor.Body : accessor.ExpressionBody;
    }
}