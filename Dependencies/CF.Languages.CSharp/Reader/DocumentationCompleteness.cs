using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// Checks whether a method or constructor's XML documentation comment covers its contract.
/// </summary>
internal static class DocumentationCompleteness
{
    private static string InheritDocTag { get; } = "inheritdoc";
    private static string SummaryTag { get; } = "summary";
    private static string ParamTag { get; } = "param";
    private static string TypeParamTag { get; } = "typeparam";
    private static string ReturnsTag { get; } = "returns";
    private static string NameAttribute { get; } = "name";
    private static string TaskTypeName { get; } = "Task";
    private static string ValueTaskTypeName { get; } = "ValueTask";

    /// <summary>The catalog property name for documentation completeness.</summary>
    public static string PropertyName { get; } = "documentationComplete";

    /// <summary>
    /// Whether the method's documentation comment is complete: an inheritdoc element, or a summary, a param for every
    /// parameter, a typeparam for every type parameter, and a returns element when the method returns a value.
    /// </summary>
    public static bool IsComplete(MethodDeclarationSyntax node)
    {
        var comments = DeclarationFacts.DocumentationComments(node);

        if(comments.Count == 0)
            return false;

        if(HasTopLevelElement(comments, InheritDocTag))
            return true;

        if(!HasTopLevelElement(comments, SummaryTag))
            return false;

        if(!CoversParameters(node.ParameterList, comments))
            return false;

        if(!CoversTypeParameters(node.TypeParameterList, comments))
            return false;

        if(RequiresReturnDocumentation(node.ReturnType) && !HasTopLevelElement(comments, ReturnsTag))
            return false;

        return true;
    }

    /// <summary>
    /// Whether the constructor's documentation comment is complete: an inheritdoc element, or a summary and a param for
    /// every parameter.
    /// </summary>
    public static bool IsComplete(ConstructorDeclarationSyntax node)
    {
        var comments = DeclarationFacts.DocumentationComments(node);

        if(comments.Count == 0)
            return false;

        if(HasTopLevelElement(comments, InheritDocTag))
            return true;

        if(!HasTopLevelElement(comments, SummaryTag))
            return false;

        return CoversParameters(node.ParameterList, comments);
    }

    private static bool CoversParameters(ParameterListSyntax parameterList, IReadOnlyList<SyntaxTrivia> comments)
    {
        if(parameterList.Parameters.Count == 0)
            return true;

        var documented = CollectNamedElements(comments, ParamTag);

        for(var i = 0; i < parameterList.Parameters.Count; i++)
        {
            var parameterName = parameterList.Parameters[i].Identifier.ValueText;

            if(parameterName.Length == 0)
                continue;

            if(!documented.Contains(parameterName))
                return false;
        }

        return true;
    }

    private static bool CoversTypeParameters(TypeParameterListSyntax typeParameterList, IReadOnlyList<SyntaxTrivia> comments)
    {
        if(typeParameterList == null || typeParameterList.Parameters.Count == 0)
            return true;

        var documented = CollectNamedElements(comments, TypeParamTag);

        for(var i = 0; i < typeParameterList.Parameters.Count; i++)
        {
            var typeParameterName = typeParameterList.Parameters[i].Identifier.ValueText;

            if(typeParameterName.Length == 0)
                continue;

            if(!documented.Contains(typeParameterName))
                return false;
        }

        return true;
    }

    private static bool HasTopLevelElement(IReadOnlyList<SyntaxTrivia> comments, string elementName)
    {
        for(var i = 0; i < comments.Count; i++)
        {
            var structure = comments[i].GetStructure() as DocumentationCommentTriviaSyntax;

            if(structure == null)
                continue;

            for(var j = 0; j < structure.Content.Count; j++)
            {
                var name = TopLevelElementName(structure.Content[j]);

                if(IsPlainName(name, elementName))
                    return true;
            }
        }

        return false;
    }

    private static HashSet<string> CollectNamedElements(IReadOnlyList<SyntaxTrivia> comments, string elementName)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        for(var i = 0; i < comments.Count; i++)
        {
            var structure = comments[i].GetStructure() as DocumentationCommentTriviaSyntax;

            if(structure == null)
                continue;

            for(var j = 0; j < structure.Content.Count; j++)
            {
                var contentNode = structure.Content[j];
                var tagName = TopLevelElementName(contentNode);

                if(!IsPlainName(tagName, elementName))
                    continue;

                var value = ReadNameAttribute(TopLevelElementAttributes(contentNode));

                if(value != null && value.Length > 0)
                    names.Add(value);
            }
        }

        return names;
    }

    private static XmlNameSyntax TopLevelElementName(XmlNodeSyntax node)
    {
        if(node is XmlElementSyntax element)
            return element.StartTag.Name;

        if(node is XmlEmptyElementSyntax emptyElement)
            return emptyElement.Name;

        return null;
    }

    private static SyntaxList<XmlAttributeSyntax> TopLevelElementAttributes(XmlNodeSyntax node)
    {
        if(node is XmlElementSyntax element)
            return element.StartTag.Attributes;

        if(node is XmlEmptyElementSyntax emptyElement)
            return emptyElement.Attributes;

        return default;
    }

    private static bool IsPlainName(XmlNameSyntax name, string expected)
    {
        if(name == null || name.Prefix != null)
            return false;

        return string.CompareOrdinal(name.LocalName.ValueText, expected) == 0;
    }

    private static string ReadNameAttribute(SyntaxList<XmlAttributeSyntax> attributes)
    {
        for(var i = 0; i < attributes.Count; i++)
        {
            var attribute = attributes[i];

            if(!IsPlainName(attribute.Name, NameAttribute))
                continue;

            if(attribute is XmlNameAttributeSyntax nameAttribute)
            {
                if(nameAttribute.Identifier.Identifier.IsMissing)
                    return null;

                return nameAttribute.Identifier.Identifier.ValueText;
            }

            if(attribute is XmlTextAttributeSyntax textAttribute)
                return ReadTextTokens(textAttribute.TextTokens);
        }

        return null;
    }

    private static string ReadTextTokens(SyntaxTokenList tokens)
    {
        var builder = new StringBuilder();

        for(var i = 0; i < tokens.Count; i++)
        {
            builder.Append(tokens[i].ValueText);
        }

        return builder.ToString();
    }

    private static bool RequiresReturnDocumentation(TypeSyntax returnType)
    {
        if(returnType is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword))
            return false;

        var identifier = RightmostSimpleName(returnType) as IdentifierNameSyntax;

        if(identifier == null)
            return true;

        var name = identifier.Identifier.ValueText;

        if(string.CompareOrdinal(name, TaskTypeName) == 0)
            return false;

        return string.CompareOrdinal(name, ValueTaskTypeName) != 0;
    }

    private static SimpleNameSyntax RightmostSimpleName(TypeSyntax type)
    {
        if(type is SimpleNameSyntax simple)
            return simple;

        if(type is QualifiedNameSyntax qualified)
            return qualified.Right;

        if(type is AliasQualifiedNameSyntax aliased)
            return aliased.Name;

        return null;
    }
}