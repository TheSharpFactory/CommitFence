namespace CF.Core.Services;

/// <summary>A direction from one module to another.</summary>
public sealed record StructureDirection(string From, string To)
{
    /// <inheritdoc />
    public override string ToString()
    {
        return From + " -> " + To;
    }
}