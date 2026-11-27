using CF.Core.Code;

namespace CF.Languages.CSharp.Catalog.Types;

// The names of this type's own properties go in this file as internal const string, next to the type that uses them:
// CSharpNames is not edited. A rule that uses this type or any property of it asks for CatalogProperties.CoverageRuleVersion.

/// <summary>
/// The constructor artifact type: a constructor declaration. Not made yet: Create returns nothing, and the catalog skips it.
/// </summary>
internal static class ConstructorType
{
    /// <summary>Nothing yet.</summary>
    public static ArtifactType? Create()
    {
        return null;
    }
}
