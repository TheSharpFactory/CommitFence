using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The elements an existing documentation comment has at its top level, read the way the reader of the code reads them: a
/// summary, an inheritdoc, a returns, and the names its param and typeparam elements are about.
/// </summary>
internal sealed class CommentElements
{
    private static string InheritDocTag { get; } = "inheritdoc";

    private static string SummaryTag { get; } = "summary";

    private static string ParamTag { get; } = "param";

    private static string TypeParamTag { get; } = "typeparam";

    private static string ReturnsTag { get; } = "returns";

    private static string NameAttribute { get; } = "name";

    private readonly HashSet<string> _params = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _typeParams = new HashSet<string>(StringComparer.Ordinal);

    private CommentElements()
    {
    }

    /// <summary>True when the comment has an inheritdoc element: it takes its words from elsewhere.</summary>
    public bool HasInheritDoc { get; private set; }

    /// <summary>True when the comment has a summary element.</summary>
    public bool HasSummary { get; private set; }

    /// <summary>True when the comment has a returns element.</summary>
    public bool HasReturns { get; private set; }

    /// <summary>Where the first returns element starts in the text; -1 when there is none.</summary>
    public int ReturnsStart { get; private set; } = -1;

    /// <summary>True when the XML of the comment does not parse.</summary>
    public bool IsMalformed { get; private set; }

    /// <summary>Whether the comment has a param element about the name.</summary>
    /// <param name="name">The name of the parameter.</param>
    public bool HasParam(string name)
    {
        return _params.Contains(name);
    }

    /// <summary>Whether the comment has a typeparam element about the name.</summary>
    /// <param name="name">The name of the type parameter.</param>
    public bool HasTypeParam(string name)
    {
        return _typeParams.Contains(name);
    }

    /// <summary>Reads the elements of the comments.</summary>
    /// <param name="pieces">The documentation comments of the declaration.</param>
    public static CommentElements Read(IReadOnlyList<SyntaxTrivia> pieces)
    {
        var elements = new CommentElements();

        foreach(var piece in pieces)
        {
            var structure = piece.GetStructure() as DocumentationCommentTriviaSyntax;

            if(structure == null)
                continue;

            if(IsBroken(structure))
                elements.IsMalformed = true;

            foreach(var content in structure.Content)
            {
                elements.Note(content);
            }
        }

        return elements;
    }

    private void Note(XmlNodeSyntax content)
    {
        var name = NameOf(content);

        if(IsPlain(name, InheritDocTag))
            HasInheritDoc = true;

        if(IsPlain(name, SummaryTag))
            HasSummary = true;

        if(IsPlain(name, ReturnsTag))
            NoteReturns(content);

        if(IsPlain(name, ParamTag))
            AddName(_params, content);

        if(IsPlain(name, TypeParamTag))
            AddName(_typeParams, content);
    }

    private void NoteReturns(XmlNodeSyntax content)
    {
        if(ReturnsStart < 0)
            ReturnsStart = content.SpanStart;

        HasReturns = true;
    }

    private static void AddName(HashSet<string> names, XmlNodeSyntax content)
    {
        var value = ReadName(AttributesOf(content));

        if(value != null && value.Length > 0)
            names.Add(value);
    }

    // A comment whose XML the parser could not read has a token that is missing, or a diagnostic.
    private static bool IsBroken(DocumentationCommentTriviaSyntax structure)
    {
        if(structure.ContainsDiagnostics)
            return true;

        foreach(var token in structure.DescendantTokens())
        {
            if(token.IsMissing)
                return true;
        }

        return false;
    }

    private static XmlNameSyntax NameOf(XmlNodeSyntax node)
    {
        if(node is XmlElementSyntax element)
            return element.StartTag.Name;

        if(node is XmlEmptyElementSyntax emptyElement)
            return emptyElement.Name;

        return null;
    }

    private static SyntaxList<XmlAttributeSyntax> AttributesOf(XmlNodeSyntax node)
    {
        if(node is XmlElementSyntax element)
            return element.StartTag.Attributes;

        if(node is XmlEmptyElementSyntax emptyElement)
            return emptyElement.Attributes;

        return default;
    }

    private static bool IsPlain(XmlNameSyntax name, string expected)
    {
        if(name == null || name.Prefix != null)
            return false;

        return string.CompareOrdinal(name.LocalName.ValueText, expected) == 0;
    }

    private static string ReadName(SyntaxList<XmlAttributeSyntax> attributes)
    {
        foreach(var attribute in attributes)
        {
            if(!IsPlain(attribute.Name, NameAttribute))
                continue;

            if(attribute is XmlNameAttributeSyntax nameAttribute)
            {
                if(nameAttribute.Identifier.Identifier.IsMissing)
                    return null;

                return nameAttribute.Identifier.Identifier.ValueText;
            }

            if(attribute is XmlTextAttributeSyntax textAttribute)
                return TextOf(textAttribute.TextTokens);
        }

        return null;
    }

    private static string TextOf(SyntaxTokenList tokens)
    {
        var builder = new StringBuilder();

        foreach(var token in tokens)
        {
            builder.Append(token.ValueText);
        }

        return builder.ToString();
    }
}