using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The word writtenAccess: the access modifier a declaration writes, set on the access of the object of the model. It stands
/// for the four keywords public, private, protected and internal.
/// </summary>
internal sealed class WrittenAccessWord : IDeclarationWord
{
    /// <inheritdoc />
    public string Property
    {
        get
        {
            return CSharpNames.WrittenAccess;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> Values
    {
        get
        {
            return AccessValues.All;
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
    /// <remarks>A rule that names no value, as one that asks for any access but none, writes one.</remarks>
    public bool WritesAccess(IReadOnlyList<PropertyValue> values)
    {
        if(values.Count == 0)
            return true;

        foreach(var value in values)
        {
            if(AccessValues.ModifierOf(value) != AccessModifiers.None)
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public bool AppliesTo(ArtifactKind kind)
    {
        return true;
    }

    /// <inheritdoc />
    public IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site)
    {
        var current = ((ComplexDeclarationBase)site.Model).AccessModifier;
        var values = new List<ReachableValue>();

        foreach(var value in AccessValues.All)
        {
            var modifier = AccessValues.ModifierOf(value);

            if(modifier != current && AccessValues.IsAllowedAt(site, modifier))
                values.Add(new ReachableValue(value, DefaultAccess.Keeps(site, current, modifier)));
        }

        return values;
    }

    /// <inheritdoc />
    public void Set(DeclarationBase declaration, PropertyValue value)
    {
        declaration.AccessModifier = AccessValues.ModifierOf(value);
    }

    /// <inheritdoc />
    public bool StandsFor(string keyword)
    {
        return ModifierKeywords.IsAccess(keyword);
    }

    /// <inheritdoc />
    public string EffectOf(DeclarationSite site, PropertyValue value)
    {
        var from = site.Model.AccessModifier;
        var to = AccessValues.ModifierOf(value);

        if(DefaultAccess.Keeps(site, from, to))
            return null;

        return AccessEffect.Of(site, from, to);
    }
}