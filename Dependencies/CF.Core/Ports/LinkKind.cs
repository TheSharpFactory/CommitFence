namespace CF.Core.Ports;

/// <summary>
/// Whether a path below a folder passes through a symbolic link or a junction, and where that link ends.
/// </summary>
public enum LinkKind
{
    /// <summary>
    /// No part of the path below the folder is a link: the path is the file's own.
    /// </summary>
    None,

    /// <summary>
    /// The path passes through a link, and every link on the way ends inside the folder: the file has a real path there.
    /// </summary>
    Inside,

    /// <summary>
    /// The path passes through a link that leads outside the folder. Nothing of the place it leads to was read.
    /// </summary>
    Outside,

    /// <summary>
    /// The path passes through a link whose end cannot be told: the link or its target cannot be read, the target does
    /// not exist, or one link leads to the next more times than are followed. Also an entry on the way that cannot be read
    /// at all, which is not known to be a link.
    /// </summary>
    Unknown
}