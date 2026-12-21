using System.Collections.Generic;
using CF.Core.Code;
using static CF.Analysis.Catalog.CatalogProperties;

namespace CF.Analysis.Catalog.Types;

/// <summary>
/// The property artifact type: a property or indexer declaration.
/// </summary>
internal static class PropertyType
{
    /// <summary>The name of the property artifact.</summary>
    public static string Name { get; } = "property";

    /// <summary>Whether the property is declared static.</summary>
    public static string IsStatic { get; } = "isStatic";

    /// <summary>The access of the set or init accessor, or none when there is neither.</summary>
    public static string SetterAccess { get; } = "setterAccess";

    /// <summary>Whether the property has an init accessor.</summary>
    public static string HasInit { get; } = "hasInit";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            Syntax(CSharpNames.Name, PropertyValueType.Text, "The name of the property, or this for an indexer.", NoValues),
            Syntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            Syntax(CSharpNames.Modifiers, PropertyValueType.Text, "Every modifier keyword written, in the order written, separated by a space.", NoValues),
            Syntax(IsStatic, PropertyValueType.Boolean, "Whether the property is declared static.", NoValues),
            Syntax(CSharpNames.IsOverride, PropertyValueType.Boolean, "Whether the property is written with the override keyword.", NoValues),
            ExplicitInterfaceImplementation("Whether the property or indexer is written with the name of its interface before its own, as int IGauge.Value { get; }: an explicit interface implementation, where C# allows no access modifier."),
            Syntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the property is immediately declared in, or none. A record struct is a record.", ContainingTypeKinds),
            Syntax(CSharpNames.ContainingTypeWrittenAccess, PropertyValueType.Text, "The access keyword written on that type, or none.", WrittenAccesses),
            Syntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the property.", NoValues),
            Syntax(SetterAccess, PropertyValueType.Text, "The access of the set or init accessor, or none when there is neither. When the accessor writes no access, it inherits the property's access (public in an interface, private otherwise when unwritten).", WrittenAccesses),
            Syntax(HasInit, PropertyValueType.Boolean, "Whether the property has an init accessor.", NoValues),
            Syntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the property takes, attributes included, documentation comment not.", NoValues)
        };

        return new ArtifactType(Name, "A property or indexer of a class, struct, record or interface.", properties);
    }
}