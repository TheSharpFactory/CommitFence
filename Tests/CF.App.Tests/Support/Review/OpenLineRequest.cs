namespace CF.App.Tests.Support.Review;

/// <summary>
/// A file and a line the screen asked the window to open.
/// </summary>
internal sealed record OpenLineRequest
{
    public OpenLineRequest(string path, int line)
    {
        Path = path;
        Line = line;
    }

    public string Path { get; }

    public int Line { get; }
}