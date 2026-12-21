using System.Collections.Generic;
using CF.Core.Code;
using static CF.Analysis.Catalog.CatalogProperties;

namespace CF.Analysis.Catalog.Types;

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
            Syntax(CSharpNames.Name, PropertyValueType.Text, "The name of the first variable declared by the field.", NoValues),
            Syntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            Syntax(CSharpNames.Modifiers, PropertyValueType.Text, "Every modifier keyword written, in the order written, separated by a space.", NoValues),
            Syntax(IsConst, PropertyValueType.Boolean, "Whether the field is declared const.", NoValues),
            Syntax(IsStatic, PropertyValueType.Boolean, "Whether the field is declared static.", NoValues),
            Syntax(IsReadonly, PropertyValueType.Boolean, "Whether the field is declared readonly.", NoValues),
            Syntax(Variables, PropertyValueType.Number, "How many variables the field declaration declares.", NoValues),
            Syntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the field is immediately declared in, or none. A record struct is a record.", ContainingTypeKinds),
            Syntax(CSharpNames.ContainingTypeWrittenAccess, PropertyValueType.Text, "The access keyword written on that type, or none.", WrittenAccesses),
            Syntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the field.", NoValues),
            Meaning(NeededAsConstant, PropertyValueType.Boolean, "For a const field: whether the language needs it to be a constant, as the compiler says. That is when it is named in an attribute argument, a case label or a constant pattern, a goto case, the default value of a parameter, the value of an enum member, the size of a fixed-size buffer, or the initializer of another const field that is needed itself. A name inside nameof or typeof does not count. false on a field that is not const. Known limit: only uses in the same compilation are seen, so a const used only from another project reads false. Code that no build compiled (switched off by #if) is not judged.", NoValues)
        };

        return new ArtifactType(Field, "A field of a class, struct, record or interface.", properties);
    }
}