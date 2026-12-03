namespace CF.Core.Ports;

/// <summary>
/// The answer for one path below a folder: whether it passes through a link, where it ends, and the first link on the way.
/// </summary>
public sealed class LinkedPath
{
    /// <summary>
    /// Creates an answer.
    /// </summary>
    /// <param name="path">The path as it was asked.</param>
    /// <param name="kind">Whether the path passes through a link, and where that link ends.</param>
    /// <param name="realPath">The file's own path relative to the folder, with <c>/</c> between its parts; null when the end is not inside the folder.</param>
    /// <param name="link">The first link on the way, relative to the folder, with <c>/</c> between its parts; null when there is none.</param>
    public LinkedPath(string path, LinkKind kind, string realPath, string link)
    {
        Path = path;
        Kind = kind;
        RealPath = realPath;
        Link = link;
    }

    /// <summary>
    /// An answer for a path that passes through no link: its real path is the path itself.
    /// </summary>
    /// <param name="path">The path as it was asked.</param>
    /// <returns>The answer of kind <see cref="LinkKind.None"/>.</returns>
    public static LinkedPath Plain(string path)
    {
        return new LinkedPath(path, LinkKind.None, path, null);
    }

    /// <summary>
    /// An answer for a path with an entry on the way that cannot be read: whether that entry is a link is not known, so no
    /// link is named, and nothing behind it is opened.
    /// </summary>
    /// <param name="path">The path as it was asked.</param>
    /// <param name="readError">Why the entry cannot be read, as the system says it.</param>
    /// <returns>The answer of kind <see cref="LinkKind.Unknown"/> with no link.</returns>
    public static LinkedPath Unreadable(string path, string readError)
    {
        return new LinkedPath(path, LinkKind.Unknown, null, null) { ReadError = readError };
    }

    /// <summary>
    /// The path as it was asked.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Why an entry on the way cannot be read, as the system says it; null when every entry looked at could be read. When it
    /// is set, <see cref="Kind"/> is <see cref="LinkKind.Unknown"/> and <see cref="Link"/> is null.
    /// </summary>
    public string ReadError { get; private init; }

    /// <summary>
    /// Whether the path passes through a link, and where that link ends.
    /// </summary>
    public LinkKind Kind { get; }

    /// <summary>
    /// The file's own path relative to the folder, with <c>/</c> between its parts: the path itself when
    /// <see cref="Kind"/> is <see cref="LinkKind.None"/>, the path with every link replaced by its target when it is
    /// <see cref="LinkKind.Inside"/>, null otherwise.
    /// </summary>
    public string RealPath { get; }

    /// <summary>
    /// The first link on the way, relative to the folder, with <c>/</c> between its parts; null when <see cref="Kind"/> is
    /// <see cref="LinkKind.None"/>, and when an entry on the way cannot be read (<see cref="ReadError"/>).
    /// </summary>
    public string Link { get; }
}