namespace CF.Core.Setup;

/// <summary>
/// What Doctor could identify about the current machine. A record, so that a copy can tell a fact that was not found.
/// </summary>
public sealed record DoctorMachineFacts
{
    /// <summary>The running product's command-line path.</summary>
    public string ProgramPath { get; init; }

    /// <summary>The running product's version.</summary>
    public string ProgramVersion { get; init; }

    /// <summary>The Git version, when found; otherwise null.</summary>
    public string GitVersion { get; init; }

    /// <summary>The selected SDK version, or the newest installed version found; otherwise null.</summary>
    public string SdkVersion { get; init; }

    /// <summary>Where the product keeps its local data, when available; otherwise null.</summary>
    public string DataFolder { get; init; }
}