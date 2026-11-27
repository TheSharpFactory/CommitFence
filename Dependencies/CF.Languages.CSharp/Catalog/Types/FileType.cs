using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The file artifact type.
/// </summary>
internal static class FileType
{
    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType? Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            new PropertyDescriptor(CSharpNames.Name, PropertyKind.Syntax, PropertyValueType.Text, "The file name, including its extension and without its directory.", NoValues) { ReadsFileName = true },
            Syntax(CSharpNames.TypesInFile, PropertyValueType.Number, "How many top-level classes, records, structs, interfaces, enums and delegates this file declares.", NoValues)
        };

        return new ArtifactType(CSharpNames.File, "A C# source file. A file rule applies when the file is added or renamed, or when any line in it changes.", properties) { RuleVersion = FileRuleVersion };
    }
}
