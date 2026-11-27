using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The field artifact type: a field declaration.
/// </summary>
internal static class FieldType
{
    internal const string Field = "field";
    internal const string IsConst = "isConst";
    internal const string IsStatic = "isStatic";
    internal const string IsReadonly = "isReadonly";
    internal const string Variables = "variables";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType? Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            CoverageSyntax(CSharpNames.Name, PropertyValueType.Text, "The name of the first variable declared by the field.", NoValues),
            CoverageSyntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            CoverageSyntax(CSharpNames.Modifiers, PropertyValueType.Text, "Every modifier keyword written, in the order written, separated by a space.", NoValues),
            CoverageSyntax(IsConst, PropertyValueType.Boolean, "Whether the field is declared const.", NoValues),
            CoverageSyntax(IsStatic, PropertyValueType.Boolean, "Whether the field is declared static.", NoValues),
            CoverageSyntax(IsReadonly, PropertyValueType.Boolean, "Whether the field is declared readonly.", NoValues),
            CoverageSyntax(Variables, PropertyValueType.Number, "How many variables the field declaration declares.", NoValues),
            CoverageSyntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the field is immediately declared in, or none. A record struct is a record.", ContainingTypeKinds),
            CoverageSyntax(CSharpNames.ContainingTypeWrittenAccess, PropertyValueType.Text, "The access keyword written on that type, or none.", WrittenAccesses),
            CoverageSyntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the field.", NoValues)
        };

        return new ArtifactType(Field, "A field of a class, struct, record or interface.", properties) { RuleVersion = CoverageRuleVersion };
    }
}