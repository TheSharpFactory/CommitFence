namespace CF.Core.Ports;

/// <summary>Read-only Git queries for Doctor.</summary>
public interface IDoctorGit
{
    /// <summary>Git's version, or nothing when it could not be started.</summary>
    /// <returns>The version text reported by Git, or <c>null</c> when Git could not be started.</returns>
    string ReadVersion();

    /// <summary>The repository the folder belongs to, if any.</summary>
    /// <param name="folder">The folder path to inspect.</param>
    /// <returns>The repository location, or <c>null</c> when <paramref name="folder"/> is not inside a Git repository.</returns>
    RepositoryLocation FindRepository(string folder);

    /// <summary>The effective path for the named Git hook.</summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <param name="hook">The hook name, such as <c>pre-push</c>.</param>
    /// <returns>The resolved file path where Git looks for <paramref name="hook"/>.</returns>
    string FindHook(RepositoryLocation repository, string hook);

    /// <summary>The value of a setting as the repository's hook would read it.</summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <param name="key">The Git configuration key to read.</param>
    /// <returns>The configured setting value, or <c>null</c> when unset.</returns>
    string ReadHookSetting(RepositoryLocation repository, string key);
}