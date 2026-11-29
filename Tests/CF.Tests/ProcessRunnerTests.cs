using System;
using CF.Adapters.Machine;
using CF.Core.Ports;
using Xunit;

namespace CF.Tests;

/// <summary>
/// The runner of other programs, with a real program.
/// </summary>
public sealed class ProcessRunnerTests
{
    private static readonly string[] _versionQuestion = new string[] { "--version" };

    /// <summary>
    /// A request that names no environment variables runs the program with the ones this process has.
    /// </summary>
    [Fact]
    public void ARequestWithoutEnvironmentVariablesRuns()
    {
        var request = new ProcessRequest
        {
            FileName = "dotnet",
            Arguments = _versionQuestion,
            TimeLimit = TimeSpan.FromMinutes(1)
        };

        var result = new ProcessRunner().Run(request);

        Assert.Equal(0, result.ExitCode);
        Assert.False(string.IsNullOrWhiteSpace(result.Output));
    }
}