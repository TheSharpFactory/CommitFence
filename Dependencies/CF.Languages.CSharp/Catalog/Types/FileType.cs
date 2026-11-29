using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The file artifact type.
/// </summary>
internal static class FileType
{
    /// <summary>The hasTypeNamedLikeFile property name.</summary>
    public static string HasTypeNamedLikeFile { get; } = "hasTypeNamedLikeFile";

    /// <summary>The lineEndings property name.</summary>
    public static string LineEndings { get; } = "lineEndings";

    private static readonly string[] _lineEndings = { "lf", "crlf", "cr", "mixed", "other", "none" };

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            new PropertyDescriptor
            {
                Name = CSharpNames.Name,
                Kind = PropertyKind.Syntax,
                ValueType = PropertyValueType.Text,
                Description = "The file name, including its extension and without its directory.",
                AllowedValues = NoValues,
                ReadsFileName = true
            },
            Syntax(CSharpNames.TypesInFile, PropertyValueType.Number, "How many top-level classes, records, structs, interfaces, enums and delegates this file declares.", NoValues),
            CoverageSyntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the file has.", NoValues),
            CoverageSyntax(LineEndings, PropertyValueType.Text, "How lines end: LF, CRLF, CR, mixed ASCII endings, other if there is a Unicode line separator, or none.", _lineEndings),
            new PropertyDescriptor
            {
                Name = HasTypeNamedLikeFile,
                Kind = PropertyKind.Syntax,
                ValueType = PropertyValueType.Boolean,
                Description = "Whether one of the file's top-level types of any kind, without type parameters, has the file's name before the first dot.",
                AllowedValues = NoValues,
                RuleVersion = CoverageRuleVersion,
                ReadsFileName = true
            }
        };

        return new ArtifactType(CSharpNames.File, "A C# source file. A file rule applies when the file is added or renamed, or when any line in it changes.", properties) { RuleVersion = FileRuleVersion };
    }
}