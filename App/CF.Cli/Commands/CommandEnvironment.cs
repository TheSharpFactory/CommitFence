using System.IO;

namespace CF.Cli.Commands;

/// <summary>
/// Where and with what the command line runs: the folders, the program's own path, the streams, and whether an
/// unexpected error shows its stack trace.
/// </summary>
internal sealed record CommandEnvironment
{
    /// <summary>The folder the program was started in.</summary>
    public string CurrentFolder { get; init; }

    /// <summary>The folder the program lives in.</summary>
    public string ProgramFolder { get; init; }

    /// <summary>The path of the program file.</summary>
    public string ProgramPath { get; init; }

    /// <summary>Standard input.</summary>
    public TextReader Input { get; init; }

    /// <summary>Standard output.</summary>
    public TextWriter Output { get; init; }

    /// <summary>Standard error.</summary>
    public TextWriter Error { get; init; }

    /// <summary>Whether an error nobody expected also prints its stack trace (the variable COMMITFENCE_TRACE set to 1).</summary>
    public bool ShowTrace { get; init; }

    /// <summary>Whether both standard output and standard error go to a terminal, where a person reads them.</summary>
    public bool IsTerminal { get; init; }

    /// <summary>Whether the variable CI is set, which is how a pipeline says it runs.</summary>
    public bool InContinuousIntegration { get; init; }
}