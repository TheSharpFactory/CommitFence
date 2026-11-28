using CF.Core.Code;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The statement artifact type. Not built yet: <see cref="Create" /> returns null, so the catalog leaves it out.
/// </summary>
internal static class StatementType
{
    /// <summary>The name of the statement artifact.</summary>
    internal const string Name = "statement";

    /// <summary>Makes the artifact type with its properties, or null while it is not built.</summary>
    public static ArtifactType? Create()
    {
        return null;
    }
}
