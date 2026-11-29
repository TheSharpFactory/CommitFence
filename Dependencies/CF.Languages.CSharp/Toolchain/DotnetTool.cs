using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Runs the machine's own dotnet through the process port.
/// </summary>
/// <remarks>
/// English messages, no telemetry, no build servers left behind, nothing added to the user's PATH or profile by the
/// SDK's first-run step, and none of git's variables, which a hook runs with and which would point a build at the
/// developer's repository. CommitFence never sets DOTNET_CLI_HOME: the SDK keeps using the user's own folder.
/// </remarks>
internal sealed class DotnetTool
{
    private static readonly FrozenDictionary<string, string> _environment = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",

        // The SDK's first-run step, on a machine where dotnet has not run before: it adds the global tools folder
        // (.dotnet/tools) to the user's PATH. This stops that (documented as DOTNET_ADD_GLOBAL_TOOLS_TO_PATH).
        ["DOTNET_ADD_GLOBAL_TOOLS_TO_PATH"] = "0",

        // No welcome text and no telemetry notice on first use.
        ["DOTNET_NOLOGO"] = "1",

        // Older SDKs: do not run the first-time experience, which unpacks and caches packages in the user's profile.
        ["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1",

        // First run: do not generate and trust an ASP.NET Core HTTPS development certificate in the user's certificate
        // store.
        ["DOTNET_GENERATE_ASPNET_CERTIFICATE"] = "false",

        // No background download of the lists of workload updates (that is network use), and no workload integrity
        // check on first run.
        ["DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE"] = "1",
        ["DOTNET_SKIP_WORKLOAD_INTEGRITY_CHECK"] = "1",
        ["DOTNET_CLI_UI_LANGUAGE"] = "en",
        ["VSLANG"] = "1033",
        ["MSBUILDDISABLENODEREUSE"] = "1",
        ["GIT_DIR"] = null,
        ["GIT_WORK_TREE"] = null,
        ["GIT_INDEX_FILE"] = null,
        ["GIT_PREFIX"] = null,
        ["GIT_OBJECT_DIRECTORY"] = null,
        ["GIT_ALTERNATE_OBJECT_DIRECTORIES"] = null,
        ["GIT_QUARANTINE_PATH"] = null
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly IProcessRunner _processRunner;

    public DotnetTool(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public ProcessResult Run(string workingFolder, IReadOnlyList<string> arguments, TimeSpan timeLimit)
    {
        return _processRunner.Run(new ProcessRequest
        {
            FileName = "dotnet",
            Arguments = arguments,
            WorkingFolder = workingFolder,
            Environment = _environment,
            TimeLimit = timeLimit
        });
    }

    /// <summary>
    /// The error lines of a tool's output, each without the project file the tool appends, the first few joined into
    /// one sentence.
    /// </summary>
    public static string SummarizeErrors(ProcessResult result)
    {
        if(result.TimedOut)
            return result.Error.Trim();

        var errors = new List<string>();
        var seenErrors = new HashSet<string>(StringComparer.Ordinal);
        var first = (string)null;

        CollectLines(result.Output, errors, seenErrors, ref first);
        CollectLines(result.Error, errors, seenErrors, ref first);

        if(errors.Count > 0)
            return string.Join("; ", errors);

        if(first != null)
            return first;

        return $"dotnet ended with exit code {result.ExitCode} and said nothing";
    }

    private static void CollectLines(string text, List<string> errors, HashSet<string> seenErrors, ref string first)
    {
        if(string.IsNullOrEmpty(text))
            return;

        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var raw = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            var line = raw.Trim();

            if(line.IsEmpty)
                continue;

            if(first == null)
                first = line.ToString();

            if(errors.Count < 3 && line.Contains("error ".AsSpan(), StringComparison.Ordinal))
            {
                var cleaned = RemoveProjectSuffix(line);

                if(seenErrors.Add(cleaned))
                    errors.Add(cleaned);
            }
        }
    }

    private static string RemoveProjectSuffix(ReadOnlySpan<char> line)
    {
        var bracket = line.LastIndexOf(" [".AsSpan(), StringComparison.Ordinal);

        return bracket > 0 && line[line.Length - 1] == ']' ? line.Slice(0, bracket).ToString() : line.ToString();
    }
}