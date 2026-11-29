namespace CF.Languages.CSharp.Toolchain;

/// <summary>The version and roll-forward policy, as written by the repository.</summary>
internal sealed record DoctorSdkOptions(string Version, string RollForward);