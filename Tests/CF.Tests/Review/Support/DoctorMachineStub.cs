using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

internal sealed class DoctorMachineStub(string programPath) : IDoctorMachine
{
    public string ProgramPath { get; } = programPath;

    public string Version { get; init; } = FixedProduct.ProgramVersion;
    public string ComponentVersion { get; init; }

    public string FindOnPath(string name)
    {
        return ProgramPath;
    }

    public bool SamePath(string left, string right)
    {
        return Path.GetFullPath(left) == Path.GetFullPath(right);
    }

    public string ReadVersion(string path)
    {
        return Path.GetFileName(path) == "CF.Meaning.dll" ? ComponentVersion ?? Version : Version;
    }

    public bool IsExecutable(string path)
    {
        return true;
    }
}