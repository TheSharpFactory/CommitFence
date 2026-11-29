namespace CF.Core.Rules.Settings;

/// <summary>
/// An explicit null in the settings text: the path of its value and where it starts.
/// </summary>
internal sealed class JsonNullPlace
{
    public JsonNullPlace(string path, TextPosition position)
    {
        Path = path;
        Position = position;
    }

    public string Path { get; }

    public TextPosition Position { get; }
}