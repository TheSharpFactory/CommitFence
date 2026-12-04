namespace CF.Core.Services;

/// <summary>
/// The file a rule is tried on: its name as the trial shows it, its full path and the repository it is in.
/// </summary>
internal sealed class SampleFile
{
    public SampleFile(string shownName, string fullPath, string repositoryFolder)
    {
        ShownName = shownName;
        FullPath = fullPath;
        RepositoryFolder = repositoryFolder;
    }

    /// <summary>The path from the folder of the settings file, with forward slashes.</summary>
    public string ShownName { get; }

    /// <summary>The full path of the file, read by its real path.</summary>
    public string FullPath { get; }

    /// <summary>The work folder of the repository the file is in; null when it is in no repository.</summary>
    public string RepositoryFolder { get; }
}