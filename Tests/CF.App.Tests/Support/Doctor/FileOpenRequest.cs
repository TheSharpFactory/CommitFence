namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// A file, and a line of it when the screen names one, that the screen asked the window to open.
/// </summary>
internal sealed record FileOpenRequest
{
    public FileOpenRequest(string path, int? line)
    {
        Path = path;
        Line = line;
    }

    public string Path { get; }

    public int? Line { get; }
}