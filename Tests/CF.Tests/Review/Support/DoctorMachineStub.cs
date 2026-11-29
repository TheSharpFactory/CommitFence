using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A stub machine probe for Doctor tests with configurable program and component versions.
/// </summary>
internal sealed class DoctorMachineStub : IDoctorMachine
{
    public DoctorMachineStub(string programPath)
    {
        ProgramPath = programPath;
    }

    public string ProgramPath { get; }

    public string Version { get; init; } = FixedProduct.ProgramVersion;

    public string ComponentVersion { get; init; }

    public string FindOnPath(string name)
    {
        return ProgramPath;
    }

    public bool SamePath(string left, string right)
    {
        return string.CompareOrdinal(Path.GetFullPath(left), Path.GetFullPath(right)) == 0;
    }

    public string ReadVersion(string path)
    {
        if(string.CompareOrdinal(Path.GetFileName(path), "CF.Meaning.dll") == 0 && ComponentVersion != null)
            return ComponentVersion;

        return Version;
    }

    public bool IsExecutable(string path)
    {
        return true;
    }
}