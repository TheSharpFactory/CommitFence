using System.Collections.Generic;
using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Sets the members of the model that stand for modifiers from a modifier text: the access, static, readonly, the inheritance
/// modifier and partial. The async modifier is never touched.
/// </summary>
internal static class ModifierSetting
{
    /// <summary>Sets the object from the text.</summary>
    /// <param name="declaration">The object.</param>
    /// <param name="text">A modifier text, as the reader of the code reads it.</param>
    public static void Apply(DeclarationBase declaration, string text)
    {
        var words = ModifierTexts.WordsOf(text);
        var complex = (ComplexDeclarationBase)declaration;

        complex.AccessModifier = AccessOf(words);
        complex.IsStatic = ModifierKeywords.Has(words, ModifierKeywords.Static);
        complex.IsPartial = ModifierKeywords.Has(words, ModifierKeywords.Partial);
        complex.InheritanceModifier = InheritanceOf(words);

        if(declaration is FieldDeclaration field)
            field.IsReadonly = ModifierKeywords.Has(words, ModifierKeywords.Readonly);
    }

    private static AccessModifiers AccessOf(IReadOnlyList<string> words)
    {
        var isPublic = ModifierKeywords.Has(words, ModifierKeywords.Public);
        var isPrivate = ModifierKeywords.Has(words, ModifierKeywords.Private);
        var isProtected = ModifierKeywords.Has(words, ModifierKeywords.Protected);
        var isInternal = ModifierKeywords.Has(words, ModifierKeywords.Internal);

        if(isPublic)
            return AccessModifiers.Public;

        if(isPrivate && isProtected)
            return AccessModifiers.PrivateProtected;

        if(isProtected && isInternal)
            return AccessModifiers.ProtectedInternal;

        if(isPrivate)
            return AccessModifiers.Private;

        if(isProtected)
            return AccessModifiers.Protected;

        if(isInternal)
            return AccessModifiers.Internal;

        return AccessModifiers.None;
    }

    private static InheritanceModifiers InheritanceOf(IReadOnlyList<string> words)
    {
        if(ModifierKeywords.Has(words, ModifierKeywords.Abstract))
            return InheritanceModifiers.Abstract;

        if(ModifierKeywords.Has(words, ModifierKeywords.Sealed))
            return InheritanceModifiers.Sealed;

        if(ModifierKeywords.Has(words, ModifierKeywords.Override))
            return InheritanceModifiers.Override;

        if(ModifierKeywords.Has(words, ModifierKeywords.Virtual))
            return InheritanceModifiers.Virtual;

        if(ModifierKeywords.Has(words, ModifierKeywords.New))
            return InheritanceModifiers.New;

        return InheritanceModifiers.None;
    }
}