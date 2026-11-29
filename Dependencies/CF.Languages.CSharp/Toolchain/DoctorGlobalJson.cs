namespace CF.Languages.CSharp.Toolchain;

/// <summary>The SDK options Doctor needs to explain the selection made by dotnet.</summary>
internal sealed class DoctorGlobalJson
{
    public DoctorSdkOptions Sdk { get; init; }
}