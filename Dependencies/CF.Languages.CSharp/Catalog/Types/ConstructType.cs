using CF.Core.Code;

namespace CF.Languages.CSharp.Catalog.Types;

// The names of this type's own properties go in this file as internal const string, next to the type that uses them:
// CSharpNames is not edited. A rule that uses this type or any property of it asks for CatalogProperties.CoverageRuleVersion.

/// <summary>
/// The construct artifact type: one language construct found in a file. Not made yet: Create returns nothing, and the catalog skips it.
/// </summary>
internal static class ConstructType
{
    /// <summary>Nothing yet.</summary>
    public static ArtifactType? Create()
    {
        return null;
    }
}
