using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitCompilationUnit(CompilationUnitSyntax node)
    {
        var span = _lines.SpanBetween(node.FullSpan);
        var reach = new ArtifactReach(span, Array.Empty<SourceSpan>(), null) { IsWholeFile = true };
        var properties = FileProperties(node);

        _artifacts.Add(new Artifact
        {
            Type = CSharpNames.File,
            Language = _file.Language,
            File = _file.Path,
            Span = span,
            Properties = properties,
            Reach = reach
        });
        if(node.ContainsDirectives)
            VisitDirectives(node);

        base.VisitCompilationUnit(node);
    }

    /// <summary>The properties of the file; the two that read its name are left out when the code has no file.</summary>
    private IReadOnlyList<Property> FileProperties(CompilationUnitSyntax node)
    {
        var properties = new PropertyList();

        if(_namedPath != null)
            properties.Syntax(CSharpNames.Name, Path.GetFileName(_namedPath));

        properties.Syntax(CSharpNames.TypesInFile, CountTypes(node.Members));
        properties.Syntax(CSharpNames.Lines, CountLines(node));
        properties.Syntax(FileType.LineEndings, LineEndingsOf(node));

        if(_namedPath != null)
            properties.Syntax(FileType.HasTypeNamedLikeFile, HasTypeNamed(node.Members, ExpectedTypeName(_namedPath)));

        return properties.ToList();
    }

    private static int CountTypes(SyntaxList<MemberDeclarationSyntax> members)
    {
        var count = 0;

        foreach(var member in members)
        {
            if(member is BaseNamespaceDeclarationSyntax space)
            {
                count += CountTypes(space.Members);
            }
            else if(member is BaseTypeDeclarationSyntax || member is DelegateDeclarationSyntax)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Counts lines the way the compiler does (CR, LF, CRLF, U+0085, U+2028 and U+2029 end a line); a final line ending
    /// does not start another line, and an empty file has none.
    /// </summary>
    private static int CountLines(CompilationUnitSyntax node)
    {
        var text = node.SyntaxTree.GetText();

        if(text.Length == 0)
            return 0;

        var lines = text.Lines;
        var last = lines[lines.Count - 1];

        if(last.Span.IsEmpty)
            return lines.Count - 1;

        return lines.Count;
    }

    private static string LineEndingsOf(CompilationUnitSyntax node)
    {
        var text = node.SyntaxTree.GetText();
        var kind = "none";
        var mixed = false;

        foreach(var line in text.Lines)
        {
            var breakLength = line.SpanIncludingLineBreak.Length - line.Span.Length;

            if(breakLength == 0)
                continue;

            var current = LineEndingOf(text[line.End], breakLength);

            if(string.CompareOrdinal(current, "other") == 0)
                return current;

            if(string.CompareOrdinal(kind, "none") == 0)
            {
                kind = current;
                continue;
            }

            mixed |= string.CompareOrdinal(kind, current) != 0;
        }

        return mixed ? "mixed" : kind;
    }

    private static string LineEndingOf(char start, int length)
    {
        if(length == 2)
            return "crlf";

        if(start == '\n')
            return "lf";

        if(start == '\r')
            return "cr";

        return "other";
    }

    private static ReadOnlySpan<char> ExpectedTypeName(string filePath)
    {
        var fileName = Path.GetFileName(filePath).AsSpan();
        var firstDot = fileName.IndexOf('.');

        return firstDot < 0 ? fileName : fileName.Slice(0, firstDot);
    }

    private static bool HasTypeNamed(SyntaxList<MemberDeclarationSyntax> members, ReadOnlySpan<char> expectedName)
    {
        if(expectedName.IsEmpty)
            return false;

        foreach(var member in members)
        {
            if(member is BaseNamespaceDeclarationSyntax space)
            {
                if(HasTypeNamed(space.Members, expectedName))
                    return true;
            }
            else if(member is BaseTypeDeclarationSyntax type)
            {
                if(expectedName.SequenceEqual(type.Identifier.ValueText.AsSpan()))
                    return true;
            }
            else if(member is DelegateDeclarationSyntax delegateType)
            {
                if(expectedName.SequenceEqual(delegateType.Identifier.ValueText.AsSpan()))
                    return true;
            }
        }

        return false;
    }
}