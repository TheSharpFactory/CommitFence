using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// What a change of the modifiers of a declaration says to the person: the change itself, from the modifiers before to the
/// modifiers after, and one more sentence by the kind of change, as a possibility unless it is a certainty.
/// </summary>
internal static class ModifierEffects
{
    /// <summary>The sentences of the value, joined by one space.</summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="word">The word that sets the value.</param>
    /// <param name="value">The value.</param>
    public static string Of(DeclarationSite site, IDeclarationWord word, PropertyValue value)
    {
        var after = (ComplexDeclarationBase)site.Type.Read(site.Node).Model;

        word.Set(after, value);

        var first = ChangeSentence(site, ModifierTexts.Of(site.Type, site.Model), ModifierTexts.Of(site.Type, after));
        var second = KindSentence(site, (ComplexDeclarationBase)site.Model, after);

        if(second == null)
            return first;

        return first + " " + second;
    }

    private static string ChangeSentence(DeclarationSite site, string before, string after)
    {
        return "This changes the " + site.Type.Noun + " `" + site.Name + "` from " + Shown(before) + " to " + Shown(after) + ".";
    }

    private static string Shown(string modifiers)
    {
        if(modifiers.Length == 0)
            return "no modifier";

        return "`" + modifiers + "`";
    }

    // The first member that changed gives the sentence; the words change one member at a time.
    private static string KindSentence(DeclarationSite site, ComplexDeclarationBase before, ComplexDeclarationBase after)
    {
        if(before.AccessModifier != after.AccessModifier)
            return AccessSentence(site, before.AccessModifier, after.AccessModifier);

        if(before.IsStatic != after.IsStatic)
            return StaticSentence(site, after.IsStatic);

        if(IsReadonly(before) != IsReadonly(after))
            return ReadonlySentence(IsReadonly(after));

        if(before.InheritanceModifier != after.InheritanceModifier)
            return InheritanceSentence(site, after.InheritanceModifier);

        if(before.IsPartial != after.IsPartial)
            return PartialSentence(after.IsPartial);

        return null;
    }

    // An access that changes nothing the program does, a default written or taken away, has nothing more to say.
    private static string AccessSentence(DeclarationSite site, AccessModifiers from, AccessModifiers to)
    {
        if(DefaultAccess.Keeps(site, from, to))
            return null;

        return AccessEffect.Of(site, from, to);
    }

    private static string StaticSentence(DeclarationSite site, bool isStatic)
    {
        if(site.Model.Artifact != ArtifactKind.Field)
            return "Code that uses it may have to change.";

        if(isStatic)
            return "This makes `" + site.Name + "` one field shared by all objects.";

        return "Each object gets its own value.";
    }

    private static string ReadonlySentence(bool isReadonly)
    {
        if(isReadonly)
            return "Code that assigns it outside a constructor may stop compiling.";

        return null;
    }

    private static string InheritanceSentence(DeclarationSite site, InheritanceModifiers now)
    {
        var isClass = site.Model.Artifact == ArtifactKind.Class;

        if(now == InheritanceModifiers.Virtual)
            return "A derived class can replace it.";

        if(now == InheritanceModifiers.Sealed && isClass)
            return "No class can inherit from it.";

        if(now == InheritanceModifiers.Abstract && isClass)
            return "It can no longer be created with new.";

        return "The compiler decides whether the base class allows it.";
    }

    private static string PartialSentence(bool isPartial)
    {
        if(isPartial)
            return null;

        return "A part of it in another file may stop compiling.";
    }

    private static bool IsReadonly(ComplexDeclarationBase declaration)
    {
        var field = declaration as FieldDeclaration;

        return field != null && field.IsReadonly;
    }
}