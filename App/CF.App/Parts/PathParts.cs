namespace CF.App.Parts;

/// <summary>
/// What of a file's path a line shows: the folders before the name (grey) and the name itself (bold).
/// </summary>
internal readonly record struct PathParts
{
    public PathParts(string folders, string name)
    {
        Folders = folders;
        Name = name;
    }

    public string Folders { get; }

    public string Name { get; }
}