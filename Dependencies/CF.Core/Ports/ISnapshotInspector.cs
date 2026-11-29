namespace CF.Core.Ports;

/// <summary>Checks the private checkout without creating, moving or repairing it.</summary>
public interface ISnapshotInspector
{
    /// <summary>Reads the private checkout's health.</summary>
    /// <param name="repository">The repository whose private checkout is inspected.</param>
    /// <returns>The state, folder path, and last index timestamp of the private checkout.</returns>
    PrivateCopyStatus Inspect(RepositoryLocation repository);
}