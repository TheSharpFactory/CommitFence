using CF.Core.Code;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The compiler-warning artifact type. Not built yet: <see cref="Create" /> returns null, so the catalog leaves it out.
/// </summary>
internal static class CompilerWarningType
{
    /// <summary>The name of the compiler-warning artifact.</summary>
    internal const string Name = "compiler-warning";

    /// <summary>Makes the artifact type with its properties, or null while it is not built.</summary>
    public static ArtifactType? Create()
    {
        return null;
    }
}
