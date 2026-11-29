using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The compiler-warning artifact type, known only from the build.
/// </summary>
internal static class CompilerWarningType
{
    /// <summary>The name of the compiler-warning artifact.</summary>
    public static string Name { get; } = "compiler-warning";

    /// <summary>The compiler's diagnostic identifier, such as CS0162.</summary>
    public static string Id { get; } = "id";

    /// <summary>The compiler's diagnostic message.</summary>
    public static string Message { get; } = "message";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            CoverageMeaning(Id, PropertyValueType.Text, "The compiler diagnostic identifier, such as CS0162.", NoValues),
            CoverageMeaning(Message, PropertyValueType.Text, "The compiler diagnostic message.", NoValues)
        };

        return new ArtifactType(Name, "A C# compiler warning on a source file of the review. Only known from the build.", properties, true) { RuleVersion = CoverageRuleVersion };
    }
}