using System;
using CF.Core.Code;

namespace CF.Analysis.Catalog;

/// <summary>
/// What every artifact type of the C# catalog shares: the allowed values several properties have, and the helpers
/// that make a property.
/// </summary>
internal static class CatalogProperties
{
    public static string[] NoValues { get; } = Array.Empty<string>();

    public static string[] DeclaredAccesses { get; } = { "public", "internal", "protected", "private", "protected internal", "private protected" };

    public static string[] WrittenAccesses { get; } = { "none", "public", "internal", "protected", "private", "protected internal", "private protected" };

    public static string[] ContainingDeclaredAccesses { get; } = { "none", "public", "internal", "protected", "private", "protected internal", "private protected" };

    public static string[] ContainingTypeKinds { get; } = { "none", "class", "struct", "record", "interface" };

    /// <summary>Whether a member is written as an explicit interface implementation, read from the file.</summary>
    public static PropertyDescriptor ExplicitInterfaceImplementation(string description)
    {
        return Syntax(CSharpNames.IsExplicitInterfaceImplementation, PropertyValueType.Boolean, description, NoValues);
    }

    /// <summary>Whether a class is written with the file keyword, read from the file.</summary>
    public static PropertyDescriptor FileLocal(string description)
    {
        return Syntax(CSharpNames.IsFileLocal, PropertyValueType.Boolean, description, NoValues);
    }

    /// <summary>A property read from the file.</summary>
    public static PropertyDescriptor Syntax(string name, PropertyValueType valueType, string description, string[] allowedValues)
    {
        return new PropertyDescriptor
        {
            Name = name,
            Kind = PropertyKind.Syntax,
            ValueType = valueType,
            Description = description,
            AllowedValues = allowedValues
        };
    }

    /// <summary>A property known from the build.</summary>
    public static PropertyDescriptor Meaning(string name, PropertyValueType valueType, string description, string[] allowedValues)
    {
        return new PropertyDescriptor
        {
            Name = name,
            Kind = PropertyKind.Meaning,
            ValueType = valueType,
            Description = description,
            AllowedValues = allowedValues
        };
    }
}