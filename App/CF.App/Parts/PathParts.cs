namespace CF.App.Parts;

/// <summary>
/// What of a file's path a line shows: the folders before the name (grey) and the name itself (bold).
/// </summary>
internal readonly record struct PathParts(string Folders, string Name);