using CF.Core.Services;

namespace CF.Tests.Review.Support;

/// <summary>
/// The name and the version a test runs as.
/// </summary>
internal sealed class FixedProduct : IProductInfoService
{
    public static string ProgramVersion { get; } = "1.2.3.0";

    public string Name
    {
        get { return "CommitFence"; }
    }

    public string Version
    {
        get { return ProgramVersion; }
    }

    /// <summary>
    /// The test product carries no release notes.
    /// </summary>
    public VersionNotes Notes
    {
        get { return null; }
    }
}