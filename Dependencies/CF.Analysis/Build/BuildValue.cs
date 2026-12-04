namespace CF.Analysis.Build;

/// <summary>
/// A text of a build file once its properties are put in, or the word that it cannot be told without building.
/// </summary>
internal sealed class BuildValue
{
    private BuildValue(string text, string unknownProperty)
    {
        Text = text;
        UnknownProperty = unknownProperty;
    }

    /// <summary>The text; null when it cannot be told.</summary>
    public string Text { get; }

    /// <summary>Whether the text is known.</summary>
    public bool Known
    {
        get { return Text != null; }
    }

    /// <summary>The property whose value could not be told, when that is why the text cannot be; null otherwise.</summary>
    public string UnknownProperty { get; }

    /// <summary>A known text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    public static BuildValue Of(string text)
    {
        return new BuildValue(text, null);
    }

    /// <summary>A text that cannot be told.</summary>
    /// <param name="property">The property whose value could not be told; null when something else could not.</param>
    /// <returns>The value.</returns>
    public static BuildValue Unknown(string property)
    {
        return new BuildValue(null, property);
    }
}