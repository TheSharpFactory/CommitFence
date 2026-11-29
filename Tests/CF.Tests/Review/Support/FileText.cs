namespace CF.Tests.Review.Support;

/// <summary>
/// One file a test writes into a project: its path and its text.
/// </summary>
internal sealed class FileText
{
    public FileText(string path, string text)
    {
        Path = path;
        Text = text;
    }

    public string Path { get; }

    public string Text { get; }
}