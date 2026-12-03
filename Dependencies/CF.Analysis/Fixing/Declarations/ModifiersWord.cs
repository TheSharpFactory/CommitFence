using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The word modifiers: every modifier keyword a declaration writes, in the order written, as one text. At a place its values
/// are the texts the writer of the model gives when exactly one of the access, static, readonly, the inheritance modifier or
/// partial is changed to another of its values. It stands for every modifier keyword but async, which it never adds and never
/// takes away: a text with async is one a method that already has it can have.
/// </summary>
internal sealed class ModifiersWord : IDeclarationWord
{
    /// <inheritdoc />
    public string Property
    {
        get
        {
            return CSharpNames.Modifiers;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> Values
    {
        get
        {
            return ModifierSpace.All;
        }
    }

    /// <inheritdoc />
    public bool ChecksOnSight
    {
        get
        {
            return true;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A text that holds an access keyword writes one. A rule that names no text, as one with a pattern, is not known to write one:
    /// the place is then left alone for the reason the model gives.
    /// </remarks>
    public bool WritesAccess(IReadOnlyList<PropertyValue> values)
    {
        foreach(var value in values)
        {
            foreach(var word in ModifierTexts.WordsOf(value.Text))
            {
                if(ModifierKeywords.IsAccess(word))
                    return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public bool AppliesTo(ArtifactKind kind)
    {
        return kind == ArtifactKind.Class || kind == ArtifactKind.Method || kind == ArtifactKind.Field || kind == ArtifactKind.Property;
    }

    /// <inheritdoc />
    public IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site)
    {
        return ModifierCandidates.At(site);
    }

    /// <inheritdoc />
    public void Set(DeclarationBase declaration, PropertyValue value)
    {
        ModifierSetting.Apply(declaration, value.Text);
    }

    /// <inheritdoc />
    public bool StandsFor(string keyword)
    {
        return ModifierKeywords.IsModifier(keyword) && string.CompareOrdinal(keyword, ModifierKeywords.Async) != 0;
    }

    /// <inheritdoc />
    public string EffectOf(DeclarationSite site, PropertyValue value)
    {
        return ModifierEffects.Of(site, this, value);
    }
}