using System;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What one review of unstaged changes is asked about: the repository, found from the folder the review was started in,
/// and the settings file it was told to use.
/// </summary>
internal sealed class UnstagedReviewRequest
{
    /// <summary>
    /// Creates the request.
    /// </summary>
    /// <param name="repository">The repository whose working folder is compared with its active index; its work folder is
    /// git's root, also when the review was started in a folder below it.</param>
    /// <param name="settingsPath">The settings file the review was told to use, or null to use the repository's own.</param>
    /// <exception cref="ArgumentNullException">The repository is null.</exception>
    public UnstagedReviewRequest(RepositoryLocation repository, string settingsPath)
    {
        ArgumentNullException.ThrowIfNull(repository);

        Repository = repository;
        SettingsPath = settingsPath;
    }

    /// <summary>The repository whose unstaged changes are reviewed.</summary>
    public RepositoryLocation Repository { get; }

    /// <summary>The settings file the review was told to use, or null when the repository's own is used.</summary>
    public string SettingsPath { get; }
}