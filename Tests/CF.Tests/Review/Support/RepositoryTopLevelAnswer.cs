using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Answers a git <c>--show-toplevel</c> request with the repository folder and its <c>.git</c> directory.
/// </summary>
internal sealed class RepositoryTopLevelAnswer
{
    private readonly string _repositoryFolder;

    public RepositoryTopLevelAnswer(string repositoryFolder)
    {
        _repositoryFolder = repositoryFolder;
    }

    public ProcessResult Answer(ProcessRequest request)
    {
        return ScriptedProcessRunner.Output(_repositoryFolder + "\n" + Path.Combine(_repositoryFolder, ".git") + "\n");
    }
}