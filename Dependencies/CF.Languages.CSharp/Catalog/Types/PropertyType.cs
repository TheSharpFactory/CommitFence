using CF.Core.Code;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The property artifact type. Not built yet: <see cref="Create" /> returns null, so the catalog leaves it out.
/// </summary>
internal static class PropertyType
{
    /// <summary>The name of the property artifact.</summary>
    internal const string Name = "property";

    /// <summary>Makes the artifact type with its properties, or null while it is not built.</summary>
    public static ArtifactType? Create()
    {
        return null;
    }
}
