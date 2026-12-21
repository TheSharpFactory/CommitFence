using System.Collections.Generic;
using CF.Analysis.Reader;
using CF.Core.Code;
using static CF.Analysis.Catalog.CatalogProperties;

namespace CF.Analysis.Catalog.Types;

/// <summary>
/// The constructor artifact type: a constructor declaration.
/// </summary>
internal static class ConstructorType
{
    public static string Constructor { get; } = "constructor";
    public static string IsStatic { get; } = "isStatic";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            Syntax(CSharpNames.ParameterCount, PropertyValueType.Number, "How many parameters the constructor has.", NoValues),
            Syntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            Syntax(IsStatic, PropertyValueType.Boolean, "Whether the constructor is declared static.", NoValues),
            Syntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the constructor is immediately declared in, or none. A record struct is a record.", ContainingTypeKinds),
            Syntax(CSharpNames.ContainingTypeName, PropertyValueType.Text, "The name of that type, or empty.", NoValues),
            Syntax(CSharpNames.ContainingTypeWrittenAccess, PropertyValueType.Text, "The access keyword written on that type, or none.", WrittenAccesses),
            Syntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the constructor.", NoValues),
            Syntax(DocumentationCompleteness.PropertyName, PropertyValueType.Boolean, "Whether the documentation comment is complete: an inheritdoc element, or a summary and a param for every parameter. False when there is no documentation comment.", NoValues),
            Syntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the constructor takes, attributes included, documentation comment not.", NoValues)
        };

        return new ArtifactType(Constructor, "A constructor of a class, struct, record or interface. A primary constructor is not one.", properties);
    }
}