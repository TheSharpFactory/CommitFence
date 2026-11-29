using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>
/// What the doctor works with: the clock, the product, git and this machine as the checks see them, the data folder, the
/// file system, the private copies, the settings file and the languages, whose own checks it runs too.
/// </summary>
public sealed class DoctorServiceParts
{
    /// <summary>The clock, which dates the report.</summary>
    public IClock Clock { get; init; }

    /// <summary>The name and the version of the product.</summary>
    public IProductInfoService Product { get; init; }

    /// <summary>Git, as the checks ask it about hooks and settings.</summary>
    public IDoctorGit Git { get; init; }

    /// <summary>This machine, as the checks ask it about the program and its path.</summary>
    public IDoctorMachine Machine { get; init; }

    /// <summary>The folder the program keeps its data in.</summary>
    public IDataFolder DataFolder { get; init; }

    /// <summary>The file system.</summary>
    public IFileSystem Files { get; init; }

    /// <summary>Tells what the private copies of the repositories hold.</summary>
    public ISnapshotInspector Snapshots { get; init; }

    /// <summary>Reads the settings file of a repository.</summary>
    public SettingsFile Settings { get; init; }

    /// <summary>Every language the product can review; each brings its own checks.</summary>
    public IReadOnlyList<ILanguage> Languages { get; init; }
}