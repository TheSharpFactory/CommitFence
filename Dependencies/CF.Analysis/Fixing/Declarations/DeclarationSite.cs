using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The facts of one place a word looks at: the declaration as the model has it, and where it stands in the code.
/// </summary>
internal sealed class DeclarationSite
{
    public DeclarationSite(DeclarationType type, SyntaxNode node, DeclarationBase model)
    {
        Type = type;
        Node = node;
        Model = model;
        Around = EnclosingType.Of(node);
    }

    /// <summary>The type of the declaration.</summary>
    public DeclarationType Type { get; }

    /// <summary>The syntax node of the declaration.</summary>
    public SyntaxNode Node { get; }

    /// <summary>The declaration as an object of the model, before any value is set.</summary>
    public DeclarationBase Model { get; }

    /// <summary>The type the declaration stands in, read once for every question about it.</summary>
    public EnclosingType Around { get; }

    /// <summary>The name of the declaration.</summary>
    public string Name
    {
        get
        {
            return Model.Name;
        }
    }

    /// <summary>True when the declaration is itself partial: another part of it may be in another file.</summary>
    public bool IsPartial
    {
        get
        {
            return Model.IsPartial;
        }
    }

    /// <summary>True for a type declared directly in a namespace or in the file.</summary>
    public bool IsTopLevelType
    {
        get
        {
            return Model.Artifact == ArtifactKind.Class && (Node.Parent is BaseNamespaceDeclarationSyntax || Node.Parent is CompilationUnitSyntax);
        }
    }
}