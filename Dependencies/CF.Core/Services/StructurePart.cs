namespace CF.Core.Services;

/// <summary>A part of a module, with its kind as written in settings.</summary>
public sealed record StructurePart
{
    /// <summary>Creates a structure part.</summary>
    /// <param name="kind">The selector kind as written in settings.</param>
    /// <param name="pattern">The selector's match pattern.</param>
    public StructurePart(string kind, string pattern)
    {
        Kind = kind;
        Pattern = pattern;
    }

    /// <summary>The selector kind as written in settings.</summary>
    public string Kind { get; init; }

    /// <summary>The selector's match pattern.</summary>
    public string Pattern { get; init; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Kind + ":" + Pattern;
    }
}