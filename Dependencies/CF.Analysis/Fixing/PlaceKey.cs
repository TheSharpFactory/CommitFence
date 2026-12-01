using System.Globalization;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// What tells one place from another: where it starts, its artifact type and, for a construct, its kind. Two constructs of
/// different kinds can start at the same position, so the position alone does not name a place.
/// </summary>
internal sealed class PlaceKey
{
    public PlaceKey(string kind, int start)
    {
        Kind = kind;
        Start = start;
        Id = kind + "@" + start.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The artifact type, and for a construct its kind after a slash.</summary>
    public string Kind { get; }

    /// <summary>The position where the place starts.</summary>
    public int Start { get; }

    /// <summary>The kind and the position as one text, the same for places that are the same.</summary>
    public string Id { get; }

    /// <summary>The artifact type of an artifact, with its kind when it is a construct.</summary>
    /// <param name="artifact">The artifact.</param>
    public static string KindOf(Artifact artifact)
    {
        if(string.CompareOrdinal(artifact.Type, ConstructType.Name) != 0)
            return artifact.Type;

        var property = artifact.FindProperty(ConstructType.Kind);

        if(property == null)
            return artifact.Type;

        return artifact.Type + "/" + property.Value.Text;
    }

    /// <summary>The key of an artifact that starts at a position.</summary>
    /// <param name="artifact">The artifact.</param>
    /// <param name="start">Where it starts.</param>
    public static PlaceKey Of(Artifact artifact, int start)
    {
        return new PlaceKey(KindOf(artifact), start);
    }
}