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
    private static IReadOnlyList<string> Keywords { get; } = new List<string> { "public", "private", "protected", "internal" };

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

            if(modifier != current && IsAllowedAt(site, modifier))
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
        foreach(var known in Keywords)
        {
            if(string.CompareOrdinal(known, keyword) == 0)
                return true;
        }

        return false;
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

    // A type directly in a namespace or in the file is public, internal or has no access written.
    private static bool IsAllowedAt(DeclarationSite site, AccessModifiers modifier)
    {
        if(!site.IsTopLevelType)
            return true;

        return modifier == AccessModifiers.None || modifier == AccessModifiers.Public || modifier == AccessModifiers.Internal;
    }
}