using System;
using CF.Core.Code;

namespace CF.Analysis.Catalog;

/// <summary>
/// What every artifact type of the C# catalog shares: the rule versions, the allowed values several properties have, and
/// the helpers that make a property.
/// </summary>
internal static class CatalogProperties
{
    /// <summary>The version a rule using the file type or one of the properties added with it asks for.</summary>
    public static string FileRuleVersion { get; } = "1.0.0.6";

    /// <summary>The version a rule using any of the types or properties of the team-rules coverage asks for.</summary>
    public static string CoverageRuleVersion { get; } = "1.0.0.8";

    /// <summary>The version a rule asks for when it uses what a method says about being partial or having a body.</summary>
    public static string PartialMethodRuleVersion { get; } = "1.0.0.9";

    /// <summary>The version a rule asks for when it uses the folder of a class's file inside its project.</summary>
    public static string FolderInProjectRuleVersion { get; } = "1.0.0.13";

    /// <summary>
    /// The version a rule asks for when it uses whether a declaration is written where C# allows no access modifier: a member
    /// that is an explicit interface implementation, or a class written with file.
    /// </summary>
    public static string NoAccessModifierRuleVersion { get; } = "1.0.0.14";

    public static string[] NoValues { get; } = Array.Empty<string>();

    public static string[] DeclaredAccesses { get; } = { "public", "internal", "protected", "private", "protected internal", "private protected" };

    public static string[] WrittenAccesses { get; } = { "none", "public", "internal", "protected", "private", "protected internal", "private protected" };

    public static string[] ContainingDeclaredAccesses { get; } = { "none", "public", "internal", "protected", "private", "protected internal", "private protected" };

    public static string[] ContainingTypeKinds { get; } = { "none", "class", "struct", "record", "interface" };

    /// <summary>A property read from the file that rules written for version 1.0.0.6 can ask about, with no fixed values.</summary>
    public static PropertyDescriptor NewProperty(string name, PropertyValueType type, string description)
    {
        return new PropertyDescriptor
        {
            Name = name,
            Kind = PropertyKind.Syntax,
            ValueType = type,
            Description = description,
            AllowedValues = NoValues,
            RuleVersion = FileRuleVersion
        };
    }

    /// <summary>A property read from the file that only a rule for version 1.0.0.8 or later can ask about.</summary>
    public static PropertyDescriptor CoverageSyntax(string name, PropertyValueType valueType, string description, string[] allowedValues)
    {
        return new PropertyDescriptor
        {
            Name = name,
            Kind = PropertyKind.Syntax,
            ValueType = valueType,
            Description = description,
            AllowedValues = allowedValues,
            RuleVersion = CoverageRuleVersion
        };
    }

    /// <summary>A property known from the build that only a rule for version 1.0.0.8 or later can ask about.</summary>
    public static PropertyDescriptor CoverageMeaning(string name, PropertyValueType valueType, string description, string[] allowedValues)
    {
        return new PropertyDescriptor
        {
            Name = name,
            Kind = PropertyKind.Meaning,
            ValueType = valueType,
            Description = description,
            AllowedValues = allowedValues,
            RuleVersion = CoverageRuleVersion
        };
    }

    /// <summary>
    /// Whether a member is written as an explicit interface implementation, read from the file: only a rule for version 1.0.0.14
    /// or later can ask about it.
    /// </summary>
    public static PropertyDescriptor ExplicitInterfaceImplementation(string description)
    {
        return new PropertyDescriptor
        {
            Name = CSharpNames.IsExplicitInterfaceImplementation,
            Kind = PropertyKind.Syntax,
            ValueType = PropertyValueType.Boolean,
            Description = description,
            AllowedValues = NoValues,
            RuleVersion = NoAccessModifierRuleVersion
        };
    }

    /// <summary>
    /// Whether a class is written with the file keyword, read from the file: only a rule for version 1.0.0.14 or later can ask
    /// about it.
    /// </summary>
    public static PropertyDescriptor FileLocal(string description)
    {
        return new PropertyDescriptor
        {
            Name = CSharpNames.IsFileLocal,
            Kind = PropertyKind.Syntax,
            ValueType = PropertyValueType.Boolean,
            Description = description,
            AllowedValues = NoValues,
            RuleVersion = NoAccessModifierRuleVersion
        };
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