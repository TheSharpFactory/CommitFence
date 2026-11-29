namespace CF.Core.Services;

/// <summary>A direction from one module to another.</summary>
public sealed record StructureDirection
{
    /// <summary>Creates a structure direction.</summary>
    /// <param name="from">The module that uses the other module.</param>
    /// <param name="to">The module being used.</param>
    public StructureDirection(string from, string to)
    {
        From = from;
        To = to;
    }

    /// <summary>The module that uses the other module.</summary>
    public string From { get; init; }

    /// <summary>The module being used.</summary>
    public string To { get; init; }

    /// <inheritdoc />
    public override string ToString()
    {
        return From + " -> " + To;
    }
}