using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Xunit;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// Runs programs and git in a repository with the settings of git of the test only: no system or global configuration of the
/// machine, and none of the variables that point git at another repository.
/// </summary>
internal sealed class IsolatedProcessRun
{
    private readonly string _repository;
    private readonly Dictionary<string, string> _environment;

    public IsolatedProcessRun(string repository, string gitConfig)
    {
        _repository = repository;
        _environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_CONFIG_GLOBAL"] = gitConfig,
            ["GIT_DIR"] = null,
            ["GIT_WORK_TREE"] = null,
            ["GIT_INDEX_FILE"] = null
        };
    }

    /// <summary>
    /// Runs a program to its end and checks that it ended well.
    /// </summary>
    /// <param name="program">The program to start.</param>
    /// <param name="workingFolder">The folder it runs in.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="input">What it is given on its input, or null for nothing.</param>
    /// <returns>What it wrote to its output, without the space around it.</returns>
    public async Task<string> RunAsync(string program, string workingFolder, IReadOnlyList<string> arguments, string input = null)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = workingFolder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach(var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach(var variable in _environment)
        {
            start.Environment[variable.Key] = variable.Value;
        }

        using(var process = Process.Start(start))
        {
            var cancellation = TestContext.Current.CancellationToken;
            var output = process.StandardOutput.ReadToEndAsync(cancellation);
            var error = process.StandardError.ReadToEndAsync(cancellation);

            if(input != null)
                await process.StandardInput.WriteAsync(input.AsMemory(), cancellation);

            process.StandardInput.Close();

            if(!process.WaitForExit(TimeSpan.FromSeconds(30)))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail($"{program} did not finish.");
            }

            Assert.True(process.ExitCode == 0, await error);

            return (await output).Trim();
        }
    }

    /// <summary>
    /// Runs git in the repository and checks that it ended well.
    /// </summary>
    /// <param name="arguments">The arguments of git.</param>
    /// <returns>What git wrote to its output, without the space around it.</returns>
    public Task<string> GitAsync(params string[] arguments)
    {
        return RunAsync("git", _repository, arguments);
    }
}