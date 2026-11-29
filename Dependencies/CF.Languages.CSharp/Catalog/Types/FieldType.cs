using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The field artifact type: a field declaration.
/// </summary>
internal static class FieldType
{
    public static string Field { get; } = "field";
    public static string IsConst { get; } = "isConst";
    public static string IsStatic { get; } = "isStatic";
    public static string IsReadonly { get; } = "isReadonly";
    public static string Variables { get; } = "variables";
    public static string NeededAsConstant { get; } = "neededAsConstant";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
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
            CoverageSyntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the field.", NoValues),
            CoverageMeaning(NeededAsConstant, PropertyValueType.Boolean, "For a const field: whether the language needs it to be a constant, as the compiler says. That is when it is named in an attribute argument, a case label or a constant pattern, a goto case, the default value of a parameter, the value of an enum member, the size of a fixed-size buffer, or the initializer of another const field that is needed itself. A name inside nameof or typeof does not count. false on a field that is not const. Known limit: only uses in the same compilation are seen, so a const used only from another project reads false. Code that no build compiled (switched off by #if) is not judged.", NoValues)
        };

        return new ArtifactType(Field, "A field of a class, struct, record or interface.", properties) { RuleVersion = CoverageRuleVersion };
    }
}