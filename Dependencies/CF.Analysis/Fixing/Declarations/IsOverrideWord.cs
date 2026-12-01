using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The word isOverride: whether the declaration is written override, set on the inheritance modifier of the object of the model,
/// between Override and None. It stands for the keyword override. True is a value only where the declaration has no other
/// inheritance modifier, and false only where the declaration is override alone.
/// </summary>
internal sealed class IsOverrideWord : IDeclarationWord
{
    private static IReadOnlyList<PropertyValue> Flags { get; } = new List<PropertyValue> { PropertyValue.FromBoolean(true), PropertyValue.FromBoolean(false) };

    /// <inheritdoc />
    public string Property
    {
        get
        {
            return CSharpNames.IsOverride;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> Values
    {
        get
        {
            return Flags;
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
    public bool AppliesTo(ArtifactKind kind)
    {
        return kind == ArtifactKind.Method || kind == ArtifactKind.Property;
    }

    /// <inheritdoc />
    public IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site)
    {
        var values = new List<ReachableValue>();
        var current = ((ComplexDeclarationBase)site.Model).InheritanceModifier;

        if(current == InheritanceModifiers.None)
            values.Add(new ReachableValue(PropertyValue.FromBoolean(true), false));

        if(current == InheritanceModifiers.Override)
            values.Add(new ReachableValue(PropertyValue.FromBoolean(false), false));

        return values;
    }

    /// <inheritdoc />
    public void Set(DeclarationBase declaration, PropertyValue value)
    {
        var complex = (ComplexDeclarationBase)declaration;

        complex.InheritanceModifier = InheritanceModifiers.None;

        if(value.Flag)
            complex.InheritanceModifier = InheritanceModifiers.Override;
    }

    /// <inheritdoc />
    public bool StandsFor(string keyword)
    {
        return string.CompareOrdinal(keyword, ModifierKeywords.Override) == 0;
    }

    /// <inheritdoc />
    public string EffectOf(DeclarationSite site, PropertyValue value)
    {
        return ModifierEffects.Of(site, this, value);
    }
}