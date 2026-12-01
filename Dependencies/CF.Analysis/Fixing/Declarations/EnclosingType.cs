using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The type a declaration stands in, read one way for every question about it: its kind and its own modifiers. A member of an
/// extension block stands in the static class around the block, as <see cref="DeclarationFacts.ContainingType" /> says.
/// </summary>
internal sealed class EnclosingType
{
    private EnclosingType(EnclosingKind kind, bool isAbstract, bool isSealed, bool isStatic)
    {
        Kind = kind;
        IsAbstract = isAbstract;
        IsSealed = isSealed;
        IsStatic = isStatic;
    }

    /// <summary>The kind of the type; none when the declaration stands in no type.</summary>
    public EnclosingKind Kind { get; }

    /// <summary>True when the type is written abstract.</summary>
    public bool IsAbstract { get; }

    /// <summary>True when the type is written sealed.</summary>
    public bool IsSealed { get; }

    /// <summary>True when the type is written static.</summary>
    public bool IsStatic { get; }

    /// <summary>True for a struct and a record struct.</summary>
    public bool IsStruct
    {
        get
        {
            return Kind == EnclosingKind.Struct || Kind == EnclosingKind.RecordStruct;
        }
    }

    /// <summary>True for a class and a record class: the types that can have a base class and abstract members.</summary>
    public bool IsClassLike
    {
        get
        {
            return Kind == EnclosingKind.Class || Kind == EnclosingKind.RecordClass;
        }
    }

    /// <summary>True for a type in which every member is private when it writes no access: a class, a struct, a record or a record struct.</summary>
    public bool HasPrivateDefault
    {
        get
        {
            return IsClassLike || IsStruct;
        }
    }

    /// <summary>The word that names the kind in a sentence: class, struct, record, record struct or interface.</summary>
    public string Noun
    {
        get
        {
            switch(Kind)
            {
                case EnclosingKind.Struct:
                    return "struct";
                case EnclosingKind.RecordClass:
                    return "record";
                case EnclosingKind.RecordStruct:
                    return "record struct";
                case EnclosingKind.Interface:
                    return "interface";
                default:
                    return "class";
            }
        }
    }

    /// <summary>The type the node stands in.</summary>
    /// <param name="node">The syntax node of a declaration.</param>
    public static EnclosingType Of(SyntaxNode node)
    {
        var around = DeclarationFacts.ContainingType(node);

        if(around == null)
            return new EnclosingType(EnclosingKind.None, false, false, false);

        return new EnclosingType(KindOf(around), Has(around, SyntaxKind.AbstractKeyword), Has(around, SyntaxKind.SealedKeyword), Has(around, SyntaxKind.StaticKeyword));
    }

    private static EnclosingKind KindOf(TypeDeclarationSyntax type)
    {
        switch(type.Kind())
        {
            case SyntaxKind.StructDeclaration:
                return EnclosingKind.Struct;
            case SyntaxKind.RecordDeclaration:
                return EnclosingKind.RecordClass;
            case SyntaxKind.RecordStructDeclaration:
                return EnclosingKind.RecordStruct;
            case SyntaxKind.InterfaceDeclaration:
                return EnclosingKind.Interface;
            default:
                return EnclosingKind.Class;
        }
    }

    private static bool Has(TypeDeclarationSyntax type, SyntaxKind modifier)
    {
        return type.Modifiers.Any(modifier);
    }
}