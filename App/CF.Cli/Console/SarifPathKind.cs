namespace CF.Cli.Console;

/// <summary>
/// The forms of an absolute path that are taken out of a machine's message, each in its own pass over the text.
/// </summary>
internal enum SarifPathKind
{
    /// <summary>
    /// A rooted path inside single or double quotes, the quotes included.
    /// </summary>
    Quoted,

    /// <summary>
    /// A file:// address.
    /// </summary>
    FileUri,

    /// <summary>
    /// A path that starts with a drive letter.
    /// </summary>
    Drive,

    /// <summary>
    /// A path that starts with the name of a server.
    /// </summary>
    Unc,

    /// <summary>
    /// A path that starts with a slash.
    /// </summary>
    Unix
}