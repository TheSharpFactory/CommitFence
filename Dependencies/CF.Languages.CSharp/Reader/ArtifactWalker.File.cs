using CF.Core.Code;
using CF.Languages.CSharp.Catalog;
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
}
