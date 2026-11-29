using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Reader;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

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
            CoverageSyntax(CSharpNames.ParameterCount, PropertyValueType.Number, "How many parameters the constructor has.", NoValues),
            CoverageSyntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            CoverageSyntax(IsStatic, PropertyValueType.Boolean, "Whether the constructor is declared static.", NoValues),
            CoverageSyntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the constructor is immediately declared in, or none. A record struct is a record.", ContainingTypeKinds),
            CoverageSyntax(CSharpNames.ContainingTypeName, PropertyValueType.Text, "The name of that type, or empty.", NoValues),
            CoverageSyntax(CSharpNames.ContainingTypeWrittenAccess, PropertyValueType.Text, "The access keyword written on that type, or none.", WrittenAccesses),
            CoverageSyntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the constructor.", NoValues),
            CoverageSyntax(DocumentationCompleteness.PropertyName, PropertyValueType.Boolean, "Whether the documentation comment is complete: an inheritdoc element, or a summary and a param for every parameter. False when there is no documentation comment.", NoValues),
            CoverageSyntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the constructor takes, attributes included, documentation comment not.", NoValues)
        };

        return new ArtifactType(Constructor, "A constructor of a class, struct, record or interface. A primary constructor is not one.", properties) { RuleVersion = CoverageRuleVersion };
    }
}