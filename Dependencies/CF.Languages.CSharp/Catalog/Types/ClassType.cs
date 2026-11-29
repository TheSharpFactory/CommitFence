using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The class artifact type.
/// </summary>
internal static class ClassType
{
    /// <summary>The folder property name.</summary>
    public static string Folder { get; } = "folder";

    /// <summary>The baseTypes property name.</summary>
    public static string BaseTypes { get; } = "baseTypes";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            Syntax(CSharpNames.Name, PropertyValueType.Text, "The name of the class.", NoValues),
            Syntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            Syntax(CSharpNames.Modifiers, PropertyValueType.Text, "Every modifier keyword written, in the order written, separated by a space.", NoValues),
            CatalogProperties.Meaning(CSharpNames.DeclaredAccess, PropertyValueType.Text, "The access the class really has, as the compiler says: the language's default applied when none is written, and every part of a partial class taken together.", DeclaredAccesses),
            Syntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the class is immediately declared in, or none for a class that is not nested.", ContainingTypeKinds),
            NewProperty(CSharpNames.IsNested, PropertyValueType.Boolean, "Whether the class is declared inside another type."),
            new PropertyDescriptor
            {
                Name = CSharpNames.IsNamedLikeFile,
                Kind = PropertyKind.Syntax,
                ValueType = PropertyValueType.Boolean,
                Description = "Whether the class name, without type parameters, equals the entire file name with its .cs extension removed.",
                AllowedValues = NoValues,
                RuleVersion = FileRuleVersion,
                ReadsFileName = true
            },
            new PropertyDescriptor
            {
                Name = Folder,
                Kind = PropertyKind.Syntax,
                ValueType = PropertyValueType.Text,
                Description = "The folder of the file, relative to the repository, with forward slashes and starting with / (/ at the root).",
                AllowedValues = NoValues,
                RuleVersion = CoverageRuleVersion,
                ReadsFileName = true
            },
            CoverageSyntax(BaseTypes, PropertyValueType.Text, "The base class and interfaces as written, separated by a comma and a space, or empty when there is none.", NoValues),
            Syntax(CSharpNames.IsPartial, PropertyValueType.Boolean, "Whether this part of the class is written partial.", NoValues),
            Syntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the class takes, attributes included, documentation comment not.", NoValues),
            Syntax(CSharpNames.FitsOnOneLine, PropertyValueType.Boolean, "Whether the whole class sits on one line.", NoValues),
            Syntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the class.", NoValues),
            Syntax(CSharpNames.Attributes, PropertyValueType.Text, "The names of the attributes, as written, separated by a comma and a space.", NoValues)
        };

        return new ArtifactType(CSharpNames.Class, "A class. Structs, records and interfaces are not classes.", properties);
    }
}