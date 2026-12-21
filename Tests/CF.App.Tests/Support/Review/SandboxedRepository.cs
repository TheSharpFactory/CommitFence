using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;
using Xunit;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// A disposable repository in a temporary folder of its own, with a git configuration, a home and a data folder of its own:
/// git, the review and the command line started here never read the machine's settings or write its data.
/// </summary>
internal sealed class SandboxedRepository : IDisposable
{
    private static readonly TimeSpan _timeLimit = TimeSpan.FromMinutes(5);

    private readonly ProcessRunner _runner = new ProcessRunner();
    private readonly Dictionary<string, string> _environment;
    private readonly string _root;

    public SandboxedRepository()
    {
        _root = Path.Combine(Path.GetTempPath(), "cf-exclusion-" + Guid.NewGuid().ToString("N"));
        Folder = Path.Combine(_root, "repository");
        DataFolder = Path.Combine(_root, "data");

        var home = Path.Combine(_root, "home");
        var gitConfig = Path.Combine(_root, "gitconfig");

        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(home);
        File.WriteAllText(gitConfig, "[user]\n\tname = Exclusion Check\n\temail = exclusion@example.invalid\n[init]\n\tdefaultBranch = main\n[core]\n\tautocrlf = false\n\tlongpaths = true\n");
        _environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_GLOBAL"] = gitConfig,
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["HOME"] = home,
            ["USERPROFILE"] = home,
            ["XDG_CONFIG_HOME"] = Path.Combine(home, ".config"),
            ["COMMITFENCE_DATA_FOLDER"] = DataFolder,
            ["COMMITFENCE_USER_PATH_FILE"] = Path.Combine(_root, "userpath.txt"),
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["GIT_OPTIONAL_LOCKS"] = "0",
            ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
            ["DOTNET_NOLOGO"] = "1",
            ["GIT_DIR"] = null,
            ["GIT_WORK_TREE"] = null,
            ["GIT_INDEX_FILE"] = null,
            ["GIT_PREFIX"] = null
        };
        Git("init", "-q");
    }

    public string Folder { get; }

    public string DataFolder { get; }

    /// <summary>
    /// A path outside the repository for a report the command line writes.
    /// </summary>
    public string ReportPath
    {
        get { return Path.Combine(_root, "review.sarif"); }
    }

    /// <summary>
    /// A process runner for the product's adapters, which starts every process in this repository's environment.
    /// </summary>
    public IProcessRunner Runner
    {
        get { return new SandboxedProcessRunner(_runner, _environment); }
    }

    public void Write(string relativePath, string text)
    {
        var path = Path.Combine(Folder, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }

    public string Git(params string[] arguments)
    {
        var result = Start("git", arguments);

        Assert.True(result.ExitCode == 0, $"git {string.Join(' ', arguments)} ended with {result.ExitCode}: {result.Error}");

        return result.Output;
    }

    /// <summary>
    /// Starts the command line built with these tests in the repository's top folder and waits for it.
    /// </summary>
    public ProcessResult RunCommandLine(params string[] arguments)
    {
        var program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "commitfence.exe" : "commitfence");

        return Start(program, arguments);
    }

    public void Dispose()
    {
        if(!Directory.Exists(_root))
            return;

        // git keeps its objects read-only, which a plain delete does not remove on Windows
        foreach(var entry in Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(entry, FileAttributes.Normal);
        }

        Directory.Delete(_root, true);
    }

    private ProcessResult Start(string program, IReadOnlyList<string> arguments)
    {
        return _runner.Run(new ProcessRequest
        {
            FileName = program,
            Arguments = arguments,
            WorkingFolder = Folder,
            Environment = _environment,
            TimeLimit = _timeLimit
        });
    }
}