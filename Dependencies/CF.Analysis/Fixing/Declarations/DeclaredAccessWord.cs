using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The word declaredAccess: the access a declaration really has, as the compiler says it. It is written as the access the
/// declaration writes, and stands for the four access keywords. The values at a place are each access the language allows
/// there except the one the declaration has now.
/// </summary>
internal sealed class DeclaredAccessWord : IDeclarationWord
{
    private static IReadOnlyList<PropertyValue> AllValues { get; } = CreateValues();

    /// <inheritdoc />
    public string Property
    {
        get
        {
            return CSharpNames.DeclaredAccess;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> Values
    {
        get
        {
            return AllValues;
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
    /// <remarks>Every value is an access, and it is written as one.</remarks>
    public bool WritesAccess(IReadOnlyList<PropertyValue> values)
    {
        return true;
    }

    /// <inheritdoc />
    public bool AppliesTo(ArtifactKind kind)
    {
        return kind == ArtifactKind.Class || kind == ArtifactKind.Method;
    }

    /// <inheritdoc />
    public IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site)
    {
        var values = new List<ReachableValue>();

        if(!TryFindCurrent(site, out var current))
            return values;

        foreach(var value in AllValues)
        {
            var modifier = AccessValues.ModifierOf(value);

            if(modifier != current && AccessValues.IsAllowedAt(site, modifier))
                values.Add(new ReachableValue(value, false));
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
        return ModifierEffects.Of(site, this, value);
    }

    // The access the declaration has now: the one written, or the default of the place when none is written and the table has one.
    private static bool TryFindCurrent(DeclarationSite site, out AccessModifiers current)
    {
        current = site.Model.AccessModifier;

        if(current != AccessModifiers.None)
            return true;

        return DefaultAccess.TryFind(site, out current);
    }

    private static List<PropertyValue> CreateValues()
    {
        var values = new List<PropertyValue>();

        foreach(var text in CatalogProperties.DeclaredAccesses)
        {
            values.Add(PropertyValue.FromText(text));
        }

        return values;
    }
}