using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Adapters.Git;

/// <summary>
/// Runs the git command for one repository: always on git's folder by name, never asking for a login, never using the
/// network, and never taking the folder or work tree from the environment of a hook.
/// </summary>
internal sealed class GitRunner
{
    private static readonly FrozenDictionary<string, string> _baseEnvironment = CreateBaseEnvironment();

    private readonly IProcessRunner _processRunner;

    public GitRunner(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    private static string GitProgram { get; } = "git";

    private static string VersionPrefix { get; } = "git version ";

    public string ReadVersion()
    {
        var arguments = new List<string> { "--version" };
        var result = _processRunner.Run(new ProcessRequest
        {
            FileName = GitProgram,
            Arguments = arguments,
            Environment = _baseEnvironment,
            TimeLimit = GitTimeLimits.Query
        });

        if(result.ExitCode == -1)
            return null;

        if(result.ExitCode == 0 && result.Output.StartsWith(VersionPrefix, StringComparison.Ordinal))
            return result.Output.AsSpan(VersionPrefix.Length).Trim().ToString();

        throw new GitException(Describe(arguments, result));
    }

    public ProcessResult Run(RepositoryLocation repository, IReadOnlyList<string> arguments)
    {
        return Run(repository, arguments, new Dictionary<string, string>(StringComparer.Ordinal), null);
    }

    public ProcessResult Run(RepositoryLocation repository, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string standardInput)
    {
        var fullArguments = new List<string> { "--git-dir=" + repository.GitDirectory };

        fullArguments.AddRange(arguments);

        var result = _processRunner.Run(new ProcessRequest
        {
            FileName = GitProgram,
            Arguments = fullArguments,
            WorkingFolder = repository.WorkFolder,
            Environment = MergeEnvironment(environment),
            StandardInput = standardInput,
            TimeLimit = GitTimeLimits.Query
        });

        return RefuseTimeout(arguments, result);
    }

    public ProcessResult RunOutsideRepository(string folder, IReadOnlyList<string> arguments)
    {
        var fullArguments = new List<string> { "-C", folder };

        fullArguments.AddRange(arguments);

        var result = _processRunner.Run(new ProcessRequest
        {
            FileName = GitProgram,
            Arguments = fullArguments,
            Environment = _baseEnvironment,
            TimeLimit = GitTimeLimits.Query
        });

        return RefuseTimeout(arguments, result);
    }

    public string RunChecked(RepositoryLocation repository, IReadOnlyList<string> arguments)
    {
        return RunChecked(repository, arguments, new Dictionary<string, string>(StringComparer.Ordinal), null);
    }

    public string RunChecked(RepositoryLocation repository, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string standardInput)
    {
        var result = Run(repository, arguments, environment, standardInput);

        if(result.ExitCode != 0)
            throw new GitException(Describe(arguments, result));

        return result.Output;
    }

    public static string Describe(IReadOnlyList<string> arguments, ProcessResult result)
    {
        var command = FindCommandName(arguments);
        var reason = string.IsNullOrWhiteSpace(result.Error) ? $"exit code {result.ExitCode}" : result.Error.Trim();

        return $"git {command} failed: {reason}";
    }

    /// <summary>
    /// A git command that ran out of time says nothing about the repository: it is never read as "no" or as "nothing
    /// found", so it ends the review as incomplete.
    /// </summary>
    private static ProcessResult RefuseTimeout(IReadOnlyList<string> arguments, ProcessResult result)
    {
        if(result.TimedOut)
            throw new GitException(Describe(arguments, result), timedOut: true);

        return result;
    }

    /// <summary>
    /// The first argument that is neither an option nor a setting: the name of the git command. Empty when there is none.
    /// </summary>
    private static string FindCommandName(IReadOnlyList<string> arguments)
    {
        foreach(var argument in arguments)
        {
            if(!argument.StartsWith('-') && !argument.Contains('='))
                return argument;
        }

        return string.Empty;
    }

    private static FrozenDictionary<string, string> CreateBaseEnvironment()
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal);

        environment["GIT_DIR"] = null;
        environment["GIT_WORK_TREE"] = null;
        environment["GIT_TERMINAL_PROMPT"] = "0";
        environment["GIT_OPTIONAL_LOCKS"] = "0";
        environment["GIT_LFS_SKIP_SMUDGE"] = "1";

        // In a partial clone git fetches a missing object from the remote by itself (a lazy fetch). Git 2.44 (February
        // 2024) introduced this variable to stop that: the command fails with the missing object instead. Older git
        // does not know the variable and ignores it, so there a partial clone can still reach the network.
        environment["GIT_NO_LAZY_FETCH"] = "1";

        return environment.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static Dictionary<string, string> MergeEnvironment(IReadOnlyDictionary<string, string> environment)
    {
        var merged = new Dictionary<string, string>(_baseEnvironment, comparer: StringComparer.Ordinal);

        foreach(var variable in environment)
        {
            merged[variable.Key] = variable.Value;
        }

        return merged;
    }
}