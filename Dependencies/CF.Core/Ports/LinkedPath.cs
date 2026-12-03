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
    /// The path as it was asked.
    /// </summary>
    public string Path { get; }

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
    /// <see cref="LinkKind.None"/>.
    /// </summary>
    public string Link { get; }
}