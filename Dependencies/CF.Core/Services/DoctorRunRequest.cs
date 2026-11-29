using System;

namespace CF.Core.Services;

/// <summary>The repository folder, program and progress reporter for one Doctor run.</summary>
internal sealed class DoctorRunRequest
{
    public DoctorRunRequest(string folder, string programPath, string programVersion, IProgress<int> started)
    {
        Folder = folder;
        ProgramPath = programPath;
        ProgramVersion = programVersion;
        Started = started;
    }

    public string Folder { get; }

    public string ProgramPath { get; }

    public string ProgramVersion { get; }

    public IProgress<int> Started { get; }
}