using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>
/// What installing the program and setting a repository up work with: the user's git settings and path, git, the file
/// system, and git as the hooks are read through.
/// </summary>
public sealed class SetupServiceParts
{
    /// <summary>The user's global git settings.</summary>
    public IUserGitSettings GitSettings { get; init; }

    /// <summary>The user's PATH.</summary>
    public IUserPath UserPath { get; init; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; init; }

    /// <summary>The file system.</summary>
    public IFileSystem FileSystem { get; init; }

    /// <summary>Git, as the hook scripts of a repository are found through it.</summary>
    public IDoctorGit HookGit { get; init; }
}