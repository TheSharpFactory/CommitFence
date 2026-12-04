namespace CF.Analysis.Build;

/// <summary>
/// The value of one property after the elements read so far: its text, or where it became one that cannot be told.
/// </summary>
internal sealed class PropertyState
{
    public PropertyState(string text, BuildOrigin origin)
    {
        Text = text;
        Origin = origin;
    }

    /// <summary>The text; null when it cannot be told without building.</summary>
    public string Text { get; }

    /// <summary>Where the property became one that cannot be told; null when its text is known.</summary>
    public BuildOrigin Origin { get; }
}