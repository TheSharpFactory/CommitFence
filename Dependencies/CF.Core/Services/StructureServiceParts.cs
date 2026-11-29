using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>
/// What reading and changing a repository's structure rules work with: the file system, the lock of the settings file,
/// the languages, git, and where the last judgment of layer directions is kept.
/// </summary>
public sealed class StructureServiceParts
{
    /// <summary>The file system.</summary>
    public IFileSystem Files { get; init; }

    /// <summary>Keeps two changes of one settings file from running at once.</summary>
    public ISettingsLock SettingsLock { get; init; }

    /// <summary>Every language the product can review.</summary>
    public IReadOnlyList<ILanguage> Languages { get; init; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; init; }

    /// <summary>Keeps a repository's last judgment of layer directions.</summary>
    public IStructureJudgments Judgments { get; init; }
}