using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The values of writtenAccess in the catalog, in the catalog's order, and the access of the model each one stands for.
/// </summary>
internal static class AccessValues
{
    private static readonly AccessModifiers[] _modifiers =
    {
        AccessModifiers.None,
        AccessModifiers.Public,
        AccessModifiers.Internal,
        AccessModifiers.Protected,
        AccessModifiers.Private,
        AccessModifiers.ProtectedInternal,
        AccessModifiers.PrivateProtected
    };

    private static readonly FrozenDictionary<string, AccessModifiers> _byText = CreateByText();

    private static readonly FrozenDictionary<AccessModifiers, string> _byModifier = CreateByModifier();

    /// <summary>Every value, in the order of the catalog.</summary>
    public static IReadOnlyList<PropertyValue> All { get; } = CreateAll();

    /// <summary>Every access of the model, in the order of the catalog.</summary>
    public static IReadOnlyList<AccessModifiers> AllModifiers
    {
        get
        {
            return _modifiers;
        }
    }

    /// <summary>
    /// Whether the language allows the access at the place: a type directly in a namespace or in the file is public, internal
    /// or has no access written; anywhere else every access is allowed.
    /// </summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="modifier">The access.</param>
    public static bool IsAllowedAt(DeclarationSite site, AccessModifiers modifier)
    {
        if(!site.IsTopLevelType)
            return true;

        return modifier == AccessModifiers.None || modifier == AccessModifiers.Public || modifier == AccessModifiers.Internal;
    }

    /// <summary>The access of the model a value stands for.</summary>
    /// <param name="value">A value of writtenAccess.</param>
    public static AccessModifiers ModifierOf(PropertyValue value)
    {
        return _byText[value.Text];
    }

    /// <summary>The text of the value that stands for an access of the model.</summary>
    /// <param name="modifier">The access.</param>
    public static string TextOf(AccessModifiers modifier)
    {
        return _byModifier[modifier];
    }

    private static List<PropertyValue> CreateAll()
    {
        var values = new List<PropertyValue>();

        foreach(var text in CatalogProperties.WrittenAccesses)
        {
            values.Add(PropertyValue.FromText(text));
        }

        return values;
    }

    private static FrozenDictionary<string, AccessModifiers> CreateByText()
    {
        var table = new Dictionary<string, AccessModifiers>(StringComparer.Ordinal);

        for(var i = 0; i < _modifiers.Length; i++)
        {
            table.Add(CatalogProperties.WrittenAccesses[i], _modifiers[i]);
        }

        return table.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static FrozenDictionary<AccessModifiers, string> CreateByModifier()
    {
        var table = new Dictionary<AccessModifiers, string>();

        for(var i = 0; i < _modifiers.Length; i++)
        {
            table.Add(_modifiers[i], CatalogProperties.WrittenAccesses[i]);
        }

        return table.ToFrozenDictionary();
    }
}