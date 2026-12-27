using System.Collections.Generic;
using CF.Analysis.Reader;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// Reads C# with Roslyn's parser alone: no build, no project, no meaning. Code switched by #if is read with no symbols
/// defined.
/// </summary>
internal sealed class CSharpCodeReader : ICodeReader
{
    private static readonly CSharpParseOptions _plainOptions = new CSharpParseOptions(LanguageVersion.Latest);

    public IReadOnlyList<Artifact> Read(CodeFile file)
    {
        var nonCode = TryReadNonCode(file);

        if(nonCode != null)
            return nonCode;

        return CSharpSyntaxReader.Read(file);
    }

    public bool HasConditionalSections(CodeFile file)
    {
        if(ProjectFileReader.IsProjectFile(file.Path) || ProjectFileReader.IsSolutionFile(file.Path))
            return false;

        var tree = CSharpSyntaxTree.ParseText(file.Content, _plainOptions, file.Path);

        foreach(var trivia in tree.GetRoot().DescendantTrivia(descendIntoTrivia: true))
        {
            if(!trivia.IsDirective)
                continue;

            if(trivia.GetStructure() is BranchingDirectiveTriviaSyntax directive && !directive.BranchTaken)
                return true;
        }

        return false;
    }

    private static IReadOnlyList<Artifact> TryReadNonCode(CodeFile file)
    {
        if(ProjectFileReader.IsProjectFile(file.Path))
            return ProjectFileReader.ReadProject(file);

        if(ProjectFileReader.IsSolutionFile(file.Path))
            return ProjectFileReader.ReadSolution(file);

        return null;
    }
}