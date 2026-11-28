using System;
using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The switch-statement artifact type.
/// </summary>
internal static class SwitchStatementType
{
    /// <summary>The name of the switch statement artifact.</summary>
    internal const string Name = "switch-statement";

    /// <summary>The number of switch sections.</summary>
    internal const string Sections = "sections";

    /// <summary>The kind of the compiled expression type.</summary>
    internal const string GoverningKind = "governingKind";

    private static readonly string[] _governingKinds = { "enum", "integer", "string", "char", "boolean", "other" };

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            CoverageSyntax(Sections, PropertyValueType.Number, "How many sections the switch contains. A section can have several labels.", NoValues),
            CoverageMeaning(GoverningKind, PropertyValueType.Text, "The kind of expression type switched on: enum, integer (including native integers), string, char, boolean, or other. Nullable types count as their underlying type.", _governingKinds)
        };

        return new ArtifactType(Name, "A switch statement.", properties) { RuleVersion = CoverageRuleVersion };
    }

    /// <summary>Whether the compiler fact names a governing kind accepted by the catalog.</summary>
    public static bool IsGoverningKind(string value)
    {
        return Array.IndexOf(_governingKinds, value) >= 0;
    }
}