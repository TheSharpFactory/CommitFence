using CF.Core.Ports;

namespace CF.Core.Setup;

/// <summary>Facts available to a check in a Git repository.</summary>
public sealed class DoctorContext
{
    /// <summary>
    /// Creates the facts for a diagnosis of one repository.
    /// </summary>
    /// <param name="repository">The repository to diagnose.</param>
    public DoctorContext(RepositoryLocation repository)
    {
        Repository = repository;
    }

    /// <summary>The repository to diagnose.</summary>
    public RepositoryLocation Repository { get; init; }

    /// <summary>The command-line program in the current installation.</summary>
    public string ProgramPath { get; init; }

    /// <summary>The running product's version.</summary>
    public string ProgramVersion { get; init; }

    /// <summary>Read-only queries about the machine. Always set: the checks ask it.</summary>
    public IDoctorMachine Machine { get; init; }

    /// <summary>Read-only queries about the repository's Git configuration. Always set: the checks ask it.</summary>
    public IDoctorGit Git { get; init; }
}