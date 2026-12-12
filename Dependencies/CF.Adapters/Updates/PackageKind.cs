namespace CF.Adapters.Updates;

/// <summary>
/// The downloads of a release: the app with the command line beside it, the command line alone, and on Linux x64 also
/// the lightweight command line, which uses the .NET runtime installed on the machine.
/// </summary>
internal enum PackageKind
{
    /// <summary>
    /// The folder holds the app, so the update is CommitFence-&lt;system&gt;.zip.
    /// </summary>
    App,

    /// <summary>
    /// The folder holds only the command line, so the update is commitfence-cli-&lt;system&gt;.zip.
    /// </summary>
    CommandLine,

    /// <summary>
    /// The folder holds only the lightweight command line, so the update is commitfence-cli-&lt;system&gt;-lightweight.tar.gz.
    /// </summary>
    LightweightCommandLine
}