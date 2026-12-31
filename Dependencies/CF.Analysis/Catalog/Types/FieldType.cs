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
            Meaning(NeededAsConstant, PropertyValueType.Boolean, "For a const field: whether the language needs it to be a constant, as the compiler says. That is when it is named in an attribute argument, a case label or a constant pattern, a goto case, the default value of a parameter, the value of an enum member, the size of a fixed-size buffer, the alignment in an interpolated string, or the initializer of another const field that is needed itself. It is also when the field, or a constant expression it is part of, converts to a type that a value of its own type does not convert to, such as an int constant returned as a byte. A name inside nameof or typeof does not count. false on a field that is not const. Known limits: a review of selected files or changes reads each file alone, so a const field that another file, or code switched off by #if, may need is not judged unless its own file shows the need. Neither is one whose value goes to a parameter, a property or a type that the files read do not declare, or one whose own value is made from a constant they do not declare, where only a value that fits converts. A review of a whole folder joins the files it reads, and a const field needed only from outside that folder reads false.", NoValues)
        };

        return new ArtifactType(Field, "A field of a class, struct, record or interface.", properties);
    }
}