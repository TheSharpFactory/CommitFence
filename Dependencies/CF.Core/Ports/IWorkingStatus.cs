namespace CF.Core.Ports;

/// <summary>
/// Which files the working folder has changed, and which of those changes are staged. It reads git's status without taking a lock
/// or touching the index.
/// </summary>
public interface IWorkingStatus
{
    /// <summary>
    /// The status of the whole repository. Throws <see cref="GitException" /> when git cannot be run.
    /// </summary>
    /// <param name="repository">The repository whose working tree and index status should be read.</param>
    /// <returns>The staged and unstaged repository-relative paths.</returns>
    WorkingStatus Read(RepositoryLocation repository);
}