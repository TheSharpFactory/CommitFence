using System.IO;
using CF.Core.Ports;
using Xunit;

namespace CF.Tests.Review.Support;

/// <summary>
/// Simulates a checkout timeout on the slow ref while verifying that later refs see a clean work tree.
/// </summary>
internal sealed class SlowRefCheckoutScript
{
    private readonly FakeGit _git;

    public SlowRefCheckoutScript(FakeGit git)
    {
        _git = git;
    }

    public ProcessResult Run(ProcessRequest request)
    {
        var lockPath = request.Environment["GIT_INDEX_FILE"] + ".lock";
        var folder = request.Environment["GIT_WORK_TREE"];
        var partialPath = Path.Combine(folder, "partially-checked-out.txt");
        var tree = request.Arguments[request.Arguments.Count - 1];

        if(string.CompareOrdinal(tree, FakeGit.TreeIdOf("slow")) == 0)
        {
            File.WriteAllText(lockPath, string.Empty);
            File.WriteAllText(partialPath, "a file written before git stopped");
            return new ProcessResult(-2, string.Empty, "checkout timed out", true);
        }

        if(File.Exists(lockPath))
            return ScriptedProcessRunner.Failure(128, "the private index is still locked");

        Assert.False(File.Exists(partialPath));

        foreach(var file in _git.FilesOf(tree))
        {
            File.WriteAllText(Path.Combine(folder, file.Key), file.Value);
        }

        return ScriptedProcessRunner.Output(string.Empty);
    }
}