using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A stand-in for the dotnet command: it answers which SDK it would use, and nothing else.
/// </summary>
internal sealed class FakeDotnet : IProcessRunner
{
    public ProcessResult Run(ProcessRequest request)
    {
        var arguments = request.Arguments;

        if(arguments.Count > 0 && string.CompareOrdinal(arguments[0], "--version") == 0)
            return new ProcessResult(0, "11.0.100\n", string.Empty);

        return new ProcessResult(1, string.Empty, "error: the fake dotnet does not know " + string.Join(" ", arguments));
    }
}