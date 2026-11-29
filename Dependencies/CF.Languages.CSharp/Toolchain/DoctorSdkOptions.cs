namespace CF.Languages.CSharp.Toolchain;

/// <summary>The version and roll-forward policy, as written by the repository.</summary>
internal sealed class DoctorSdkOptions
{
    public string Version { get; init; }

    public string RollForward { get; init; }
}