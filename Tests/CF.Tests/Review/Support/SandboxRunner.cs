using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Starts what the product asks for, with the environment of a <see cref="GitSandbox" /> on top of what the request sets.
/// </summary>
internal sealed class SandboxRunner : IProcessRunner
{
    private readonly GitSandbox _sandbox;

    public SandboxRunner(GitSandbox sandbox)
    {
        _sandbox = sandbox;
    }

    public ProcessResult Run(ProcessRequest request)
    {
        return _sandbox.Execute(request);
    }
}