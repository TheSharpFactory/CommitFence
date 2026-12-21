using System;
using System.Collections.Generic;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>Reads and changes the review policy for a folder.</summary>
public interface ISettingsService
{
    /// <summary>Reads the strictness, its table, and the effect counts from the folder's files.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <returns>The current strictness and its comparison table.</returns>
    StrictnessReport Show(string folder);

    /// <summary>Saves a named preset in the folder's settings file.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="preset">The preset to apply.</param>
    /// <returns>The mapping saved for that preset.</returns>
    Strictness SetStrictness(string folder, StrictnessPreset preset);

    /// <summary>Changes strictness against the mapping on disk, optionally requiring a matching file revision.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="change">The operation that produces a new mapping from the current one.</param>
    /// <param name="expectedRevision">The expected revision, or null to use the latest saved revision.</param>
    /// <returns>The mappings and revisions before and after the change.</returns>
    StrictnessChange ChangeStrictness(string folder, Func<Strictness, Strictness> change, string expectedRevision = null);

    /// <summary>
    /// Reads the folder patterns the repository settings leave out of whole-folder reviews, normalized, in the order of the
    /// file. Throws a <see cref="SettingsException" /> when the settings file is missing or wrong.
    /// </summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <returns>The saved patterns; empty when the file names none.</returns>
    IReadOnlyList<string> ExcludedFolders(string folder)
    {
        throw new NotSupportedException("This settings service does not read excluded folders.");
    }

    /// <summary>
    /// Saves a folder pattern that whole-folder reviews leave out, after the patterns already saved. Throws a
    /// <see cref="RuleChangeException" /> when the pattern is not valid or the file cannot be changed, and a
    /// <see cref="SettingsException" /> when the settings file is missing or wrong; nothing is
    /// written then.
    /// </summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="pattern">A folder path relative to the repository, or <c>**/</c> before one for that folder at any depth.</param>
    /// <returns><see langword="true" /> when the pattern was saved; <see langword="false" /> when it was already saved.</returns>
    bool ExcludeFolder(string folder, string pattern)
    {
        throw new NotSupportedException("This settings service does not change excluded folders.");
    }

    /// <summary>
    /// Removes a saved folder pattern, matched exactly after normalization; other patterns that cover the same folder stay.
    /// Throws as <see cref="ExcludeFolder" /> does.
    /// </summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="pattern">The pattern as it was saved, or a spelling that normalizes to it.</param>
    /// <returns><see langword="true" /> when the pattern was removed; <see langword="false" /> when it was not saved.</returns>
    bool IncludeFolder(string folder, string pattern)
    {
        throw new NotSupportedException("This settings service does not change excluded folders.");
    }
}