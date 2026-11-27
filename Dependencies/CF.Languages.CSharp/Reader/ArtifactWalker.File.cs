using CF.Core.Code;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

internal sealed partial class ArtifactWalker
{
    public override void VisitCompilationUnit(CompilationUnitSyntax node)
    {
        var span = _lines.SpanBetween(node.FullSpan);
        var reach = new ArtifactReach(span, [], null) { IsWholeFile = true };
        var properties = new PropertyList()
            .Syntax(CSharpNames.Name, Path.GetFileName(_file.Path))
            .Syntax(CSharpNames.TypesInFile, CountTypes(node.Members))
            .Syntax(CSharpNames.Lines, CountLines(node))
            .Syntax(FileType.HasTypeNamedLikeFile, HasTypeNamed(node.Members, ExpectedTypeName(_file.Path)))
            .ToList();
        _artifacts.Add(new Artifact(CSharpNames.File, _file.Language, _file.Path, span, null, properties, reach));
        if(node.ContainsDirectives)
            VisitDirectives(node);

        base.VisitCompilationUnit(node);
    }

    private static int CountTypes(SyntaxList<MemberDeclarationSyntax> members)
    {
        var count = 0;
        foreach(var member in members)
        {
            if(member is BaseNamespaceDeclarationSyntax space)
                count += CountTypes(space.Members);
            else if(member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
                count++;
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