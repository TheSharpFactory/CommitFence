using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The paths and versions returned by the Doctor ports.
/// </summary>
internal sealed class DoctorGitStub : IDoctorGit
{
    private readonly string _folder;

    public DoctorGitStub(string folder)
    {
        _folder = folder;
    }

    public string ProgramSetting { get; init; }

    public string HooksFolder { get; init; }

    public RepositoryLocation Repository
    {
        get { return FindRepository(_folder); }
    }

    public string ReadVersion()
    {
        return "2.47.1";
    }

    public RepositoryLocation FindRepository(string folder)
    {
        return new RepositoryLocation(folder, Path.Combine(folder, ".git"));
    }

    public string FindHook(RepositoryLocation repository, string hook)
    {
        var folder = HooksFolder != null ? HooksFolder : Path.Combine(repository.GitDirectory, "hooks");

        return Path.Combine(folder, hook);
    }

    public string ReadHookSetting(RepositoryLocation repository, string key)
    {
        return string.CompareOrdinal(key, "core.hooksPath") == 0 ? HooksFolder : ProgramSetting;
    }
}