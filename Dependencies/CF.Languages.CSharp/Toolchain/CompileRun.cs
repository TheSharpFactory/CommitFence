namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Inputs for compiling a planned set of units in one tree and recording findings, coverage, and meaning into a report.
/// </summary>
internal sealed class CompileRun
{
    public string TreeFolder { get; init; }

    public string LogFolder { get; init; }

    public bool IsWholeReview { get; init; }

    public string SdkVersion { get; init; }

    public UnitGraph Graph { get; init; }

    public BuildPlan Plan { get; init; }

    public ToolchainReport Report { get; init; }
}