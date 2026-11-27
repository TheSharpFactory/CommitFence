using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The file artifact type.
/// </summary>
internal static class FileType
{
    /// <summary>The hasTypeNamedLikeFile property name.</summary>
    public const string HasTypeNamedLikeFile = "hasTypeNamedLikeFile";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType? Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            new PropertyDescriptor(CSharpNames.Name, PropertyKind.Syntax, PropertyValueType.Text, "The file name, including its extension and without its directory.", NoValues) { ReadsFileName = true },
            Syntax(CSharpNames.TypesInFile, PropertyValueType.Number, "How many top-level classes, records, structs, interfaces, enums and delegates this file declares.", NoValues),
            CoverageSyntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the file has.", NoValues),
            new PropertyDescriptor(HasTypeNamedLikeFile, PropertyKind.Syntax, PropertyValueType.Boolean, "Whether one of the file's top-level types of any kind, without type parameters, has the file's name before the first dot.", NoValues) { RuleVersion = CoverageRuleVersion, ReadsFileName = true }
        };

        return new ArtifactType(CSharpNames.File, "A C# source file. A file rule applies when the file is added or renamed, or when any line in it changes.", properties) { RuleVersion = FileRuleVersion };
    }
}