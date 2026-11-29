namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Where a restore that never uses the network looks for packages.
/// </summary>
internal sealed class OfflinePackageSource
{
    public OfflinePackageSource(string folder, string configurationFile)
    {
        Folder = folder;
        ConfigurationFile = configurationFile;
    }

    /// <summary>
    /// The folder that is the only package source.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    /// The NuGet configuration the restore uses in place of the repository's, or null when the repository's stays.
    /// </summary>
    public string ConfigurationFile { get; }
}