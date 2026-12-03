using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The word isPartial: whether the declaration is written partial, set on the partial member of the object of the model. It
/// stands for the keyword partial. The value at a place is the one the declaration does not have.
/// </summary>
internal sealed class IsPartialWord : IDeclarationWord
{
    private static IReadOnlyList<PropertyValue> Flags { get; } = new List<PropertyValue> { PropertyValue.FromBoolean(true), PropertyValue.FromBoolean(false) };

    /// <inheritdoc />
    public string Property
    {
        get
        {
            return CSharpNames.IsPartial;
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
        return kind == ArtifactKind.Class || kind == ArtifactKind.Method;
    }

    /// <inheritdoc />
    public IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site)
    {
        return new List<ReachableValue> { new ReachableValue(PropertyValue.FromBoolean(!site.Model.IsPartial), false) };
    }

    /// <inheritdoc />
    public void Set(DeclarationBase declaration, PropertyValue value)
    {
        declaration.IsPartial = value.Flag;
    }

    /// <inheritdoc />
    public bool StandsFor(string keyword)
    {
        return string.CompareOrdinal(keyword, ModifierKeywords.Partial) == 0;
    }

    /// <inheritdoc />
    public string EffectOf(DeclarationSite site, PropertyValue value)
    {
        return ModifierEffects.Of(site, this, value);
    }
}