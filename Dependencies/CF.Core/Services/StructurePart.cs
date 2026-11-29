namespace CF.Core.Services;

/// <summary>A part of a module, with its kind as written in settings.</summary>
public sealed record StructurePart(string Kind, string Pattern)
{
    /// <inheritdoc />
    public override string ToString()
    {
        return Kind + ":" + Pattern;
    }
}