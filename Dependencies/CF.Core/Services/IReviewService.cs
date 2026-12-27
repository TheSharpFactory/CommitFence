using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>
/// Reviews code against the rules of a settings file.
/// </summary>
public interface IReviewService
{
    /// <summary>
    /// Reviews the given files against the rules of the settings file. A file that cannot be read or does not parse
    /// makes the result incomplete.
    /// </summary>
    /// <param name="settingsPath">The settings file to use.</param>
    /// <param name="files">The files to review.</param>
    /// <param name="quick">Whether to omit checks that need a build.</param>
    /// <param name="findRepository">Finds the git repository whose top folder the excluded folders of the settings are relative to.
    /// It is asked once, and only when the settings exclude a folder. When it is null or finds none, they are relative to the
    /// folder of the settings file.</param>
    /// <returns>The findings, coverage and outcome of the review.</returns>
    /// <exception cref="SettingsException">The settings file is missing or wrong.</exception>
    ReviewResult ReviewFiles(string settingsPath, IReadOnlyList<FileToReview> files, bool quick = false, Func<RepositoryLocation> findRepository = null);

    /// <summary>
    /// Reviews what a push, the staged content or a range changes, or the whole of a folder as the last commit holds
    /// it, in the repository the folder belongs to.
    /// </summary>
    /// <remarks>
    /// A review reads the code and the settings file from the working folder, except a changed file the working folder
    /// holds in another version than the tree under review, which it judges from the text git holds. Only findings on
    /// what the change touched are kept. When the scope cannot be established the result is incomplete, never a pass.
    /// The settings file is read from the working folder unless a path is given.
    /// </remarks>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <param name="scope">The changes or committed files to review.</param>
    /// <param name="settingsPath">The settings file to use, or null to read it from the tree.</param>
    /// <returns>The findings, coverage and outcome of the review.</returns>
    /// <exception cref="SettingsException">The settings file is missing or wrong.</exception>
    /// <exception cref="ReviewTargetException">The folder or project file of a whole review cannot be used.</exception>
    ReviewResult ReviewChanges(string folder, ReviewScope scope, string settingsPath);

    /// <summary>
    /// Finds what a push of the folder's current branch would send, or the plain reason there is none.
    /// </summary>
    /// <param name="folder">A folder used to locate the current branch.</param>
    /// <returns>The outgoing changes or the reason they cannot be determined.</returns>
    PushScopeAnswer FindPushScope(string folder);

    /// <summary>
    /// Tells what the index holds now: which files are staged, how many have changes that are not staged. A review of the staged
    /// changes is <see cref="ReviewChanges" /> with <see cref="ReviewScope.ForStaged" />.
    /// </summary>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <returns>The current staged files and any limits on reading them.</returns>
    StagedAnswer FindStaged(string folder);

    /// <summary>Finds what a push of the named local branch would send, without checking it out.</summary>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <param name="branch">The name of the local branch to check.</param>
    /// <returns>The outgoing changes for that branch or the reason they cannot be determined.</returns>
    PushScopeAnswer FindPushScope(string folder, string branch);
}