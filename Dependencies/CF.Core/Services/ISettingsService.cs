using System;
using CF.Core.Rules;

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
}