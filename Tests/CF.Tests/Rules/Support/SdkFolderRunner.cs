using CF.Core.Ports;

namespace CF.Tests.Rules.Support;

/// <summary>
/// The dotnet command of a machine whose only SDK lives in a folder of the test, or of a machine with no dotnet at all.
/// </summary>
internal sealed class SdkFolderRunner : IProcessRunner
{
    public static string Version { get; } = "11.0.100";

    private readonly string _sdkRoot;

    public SdkFolderRunner(string sdkRoot)
    {
        _sdkRoot = sdkRoot;
    }

    public ProcessResult Run(ProcessRequest request)
    {
        if(_sdkRoot == null)
            return new ProcessResult(-1, string.Empty, "dotnet could not be started.");

        if(request.Arguments.Count == 1 && string.CompareOrdinal(request.Arguments[0], "--version") == 0)
            return new ProcessResult(0, Version + "\n", string.Empty);

        if(request.Arguments.Count == 1 && string.CompareOrdinal(request.Arguments[0], "--list-sdks") == 0)
            return new ProcessResult(0, $"{Version} [{_sdkRoot}]\n", string.Empty);

        return new ProcessResult(1, string.Empty, "error: the fake dotnet does not know " + string.Join(" ", request.Arguments));
    }
}