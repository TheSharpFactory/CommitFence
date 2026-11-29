using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The solution artifact type: the format of a solution file.
/// </summary>
internal static class SolutionType
{
    /// <summary>The name of the solution artifact.</summary>
    public static string Name { get; } = "solution";

    /// <summary>The solution format property name.</summary>
    public static string Format { get; } = "format";

    private static readonly string[] _formats = { "slnx", "sln" };

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            new PropertyDescriptor
            {
                Name = Format,
                Kind = PropertyKind.Syntax,
                ValueType = PropertyValueType.Text,
                Description = "The solution file format, read from the file name: slnx or sln.",
                AllowedValues = _formats,
                RuleVersion = CoverageRuleVersion,
                ReadsFileName = true
            }
        };

        return new ArtifactType(Name, "A solution file.", properties) { RuleVersion = CoverageRuleVersion };
    }
}