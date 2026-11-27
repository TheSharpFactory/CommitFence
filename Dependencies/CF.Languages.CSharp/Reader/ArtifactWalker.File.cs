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
            .Syntax(CSharpNames.Lines, CountLines(_file.Content))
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

    private static int CountLines(string content)
    {
        if(content.Length == 0)
            return 0;

        var lines = 1;
        var last = content.Length - 1;
        for(var i = 0; i < content.Length; i++)
        {
            var current = content[i];
            if(current == '\r')
            {
                if(i + 1 < content.Length && content[i + 1] == '\n')
                    i++;

                if(i < last)
                    lines++;

                continue;
            }

            if(current == '\n' && i < last)
                lines++;
        }

        return lines;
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