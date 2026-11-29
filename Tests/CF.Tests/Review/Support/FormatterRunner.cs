using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Intercepts dotnet format invocations in <see cref="FixServiceTests" /> to simulate edited files and failures.
/// </summary>
internal sealed class FormatterRunner : IProcessRunner
{
    private readonly string _outcome;
    private readonly IProcessRunner _git;
    private readonly string _source;
    private readonly string _sibling;

    public FormatterRunner(string outcome, IProcessRunner git, string source, string sibling)
    {
        _outcome = outcome;
        _git = git;
        _source = source;
        _sibling = sibling;
    }

    public ProcessResult Run(ProcessRequest request)
    {
        if(string.CompareOrdinal(request.FileName, "dotnet") != 0)
            return _git.Run(request);

        var folder = request.WorkingFolder;
        var text = "formatted source\n";

        if(string.CompareOrdinal(_outcome, "line endings") == 0)
        {
            text = "class Sample { }\n";
        }
        else if(string.CompareOrdinal(_outcome, "added lines") == 0)
        {
            text = "class Sample\n{\r\n}\n";
        }

        File.WriteAllText(Path.Combine(folder, _source), text);
        if(string.CompareOrdinal(_outcome, "second file") == 0)
            File.WriteAllText(Path.Combine(folder, _sibling), "formatted sibling\n");

        if(string.CompareOrdinal(_outcome, "new file") == 0)
            File.WriteAllText(Path.Combine(folder, "extra.txt"), "created during format\n");

        if(string.CompareOrdinal(_outcome, "error") == 0)
            return new ProcessResult(1, string.Empty, "format failed");

        if(string.CompareOrdinal(_outcome, "timeout") == 0)
            return new ProcessResult(-2, string.Empty, "format timed out", timedOut: true);

        return new ProcessResult(0, string.Empty, string.Empty);
    }
}