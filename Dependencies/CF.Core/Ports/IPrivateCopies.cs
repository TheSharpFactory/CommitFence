using System.Collections.Generic;

namespace CF.Core.Ports;

/// <summary>
/// Manages the private copies kept in the machine's data folder for reviewed repositories.
/// </summary>
public interface IPrivateCopies
{
    /// <summary>
    /// Removes the data folders of repositories whose git directory no longer exists and returns what was removed.
    /// </summary>
    /// <returns>
    /// A dictionary keyed by the full path each removed copy's <c>tree</c> folder had, mapped to the gone
    /// repository's location (its work folder and git directory paths).
    /// </returns>
    IReadOnlyDictionary<string, RepositoryLocation> RemoveGone();
}