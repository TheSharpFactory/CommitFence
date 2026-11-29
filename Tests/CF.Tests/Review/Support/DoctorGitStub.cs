using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>The paths and versions returned by the Doctor ports.</summary>
internal sealed class DoctorGitStub(string folder) : IDoctorGit
{
    public string ProgramSetting { get; init; }

    public string ReadVersion()
    {
        return "2.47.1";
    }

    public RepositoryLocation FindRepository(string folder)
    {
        return new RepositoryLocation(folder, Path.Combine(folder, ".git"));
    }

    public string HooksFolder { get; init; }

    public string FindHook(RepositoryLocation repository, string hook)
    {
        return Path.Combine(HooksFolder ?? Path.Combine(repository.GitDirectory, "hooks"), hook);
    }

    public string ReadHookSetting(RepositoryLocation repository, string key)
    {
        return key == "core.hooksPath" ? HooksFolder : ProgramSetting;
    }

    public RepositoryLocation Repository
    {
        get { return FindRepository(folder); }
    }
}