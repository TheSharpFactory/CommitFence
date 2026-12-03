using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Reads the modifiers of a declaration into the members of the model that stand for them. A modifier the model has no
/// member for is not put anywhere: it is the reason the declaration is left alone.
/// </summary>
internal static class ModifierReading
{
    /// <summary>Reads the modifiers into the object.</summary>
    /// <param name="modifiers">The modifiers of the declaration, in the order written.</param>
    /// <param name="model">The object the declaration is read into.</param>
    /// <returns>The reason a modifier cannot be written back, or nothing when every modifier went into the object.</returns>
    public static string Read(SyntaxTokenList modifiers, ComplexDeclarationBase model)
    {
        var access = new List<SyntaxToken>();

        foreach(var modifier in modifiers)
        {
            var reason = ReadOne(modifier, model, access);

            if(reason != null)
                return reason;
        }

        model.AccessModifier = AccessOf(access);

        return null;
    }

    private static string ReadOne(SyntaxToken modifier, ComplexDeclarationBase model, List<SyntaxToken> access)
    {
        switch(modifier.Kind())
        {
            case SyntaxKind.PublicKeyword:
            case SyntaxKind.PrivateKeyword:
            case SyntaxKind.ProtectedKeyword:
            case SyntaxKind.InternalKeyword:
                return ReadAccess(modifier, access);
            case SyntaxKind.StaticKeyword:
                model.IsStatic = true;

                return null;
            case SyntaxKind.PartialKeyword:
                model.IsPartial = true;

                return null;
            case SyntaxKind.ReadOnlyKeyword:
                return ReadReadonly(modifier, model);
            case SyntaxKind.AsyncKeyword:
                return ReadAsync(modifier, model);
            case SyntaxKind.AbstractKeyword:
                return ReadInheritance(modifier, model, InheritanceModifiers.Abstract);
            case SyntaxKind.SealedKeyword:
                return ReadInheritance(modifier, model, InheritanceModifiers.Sealed);
            case SyntaxKind.OverrideKeyword:
                return ReadInheritance(modifier, model, InheritanceModifiers.Override);
            case SyntaxKind.VirtualKeyword:
                return ReadInheritance(modifier, model, InheritanceModifiers.Virtual);
            case SyntaxKind.NewKeyword:
                return ReadInheritance(modifier, model, InheritanceModifiers.New);
            default:
                return DeclarationReasons.CannotWriteBack(modifier.Text);
        }
    }

    // One access keyword, or the two that make protected internal or private protected; nothing else is an access.
    private static string ReadAccess(SyntaxToken modifier, List<SyntaxToken> access)
    {
        if(access.Count == 1 && !IsPair(access[0], modifier))
            return DeclarationReasons.CannotWriteBack(modifier.Text);

        if(access.Count > 1)
            return DeclarationReasons.CannotWriteBack(modifier.Text);

        access.Add(modifier);

        return null;
    }

    private static bool IsPair(SyntaxToken first, SyntaxToken second)
    {
        return HasKinds(first, second, SyntaxKind.ProtectedKeyword, SyntaxKind.InternalKeyword)
            || HasKinds(first, second, SyntaxKind.PrivateKeyword, SyntaxKind.ProtectedKeyword);
    }

    private static bool HasKinds(SyntaxToken first, SyntaxToken second, SyntaxKind left, SyntaxKind right)
    {
        return (first.IsKind(left) && second.IsKind(right)) || (first.IsKind(right) && second.IsKind(left));
    }

    private static string ReadReadonly(SyntaxToken modifier, ComplexDeclarationBase model)
    {
        if(model is FieldDeclaration field)
        {
            field.IsReadonly = true;

            return null;
        }

        return DeclarationReasons.CannotWriteBack(modifier.Text);
    }

    private static string ReadAsync(SyntaxToken modifier, ComplexDeclarationBase model)
    {
        if(model is MethodDeclaration method)
        {
            method.IsAsync = true;

            return null;
        }

        return DeclarationReasons.CannotWriteBack(modifier.Text);
    }

    private static string ReadInheritance(SyntaxToken modifier, ComplexDeclarationBase model, InheritanceModifiers value)
    {
        if(model.InheritanceModifier != InheritanceModifiers.None)
            return DeclarationReasons.CannotWriteBack(modifier.Text);

        model.InheritanceModifier = value;

        return null;
    }

    private static AccessModifiers AccessOf(List<SyntaxToken> access)
    {
        if(access.Count == 0)
            return AccessModifiers.None;

        if(access.Count == 2)
            return PairOf(access[0], access[1]);

        switch(access[0].Kind())
        {
            case SyntaxKind.PublicKeyword:
                return AccessModifiers.Public;
            case SyntaxKind.PrivateKeyword:
                return AccessModifiers.Private;
            case SyntaxKind.ProtectedKeyword:
                return AccessModifiers.Protected;
            default:
                return AccessModifiers.Internal;
        }
    }

    private static AccessModifiers PairOf(SyntaxToken first, SyntaxToken second)
    {
        if(first.IsKind(SyntaxKind.PrivateKeyword) || second.IsKind(SyntaxKind.PrivateKeyword))
            return AccessModifiers.PrivateProtected;

        return AccessModifiers.ProtectedInternal;
    }
}