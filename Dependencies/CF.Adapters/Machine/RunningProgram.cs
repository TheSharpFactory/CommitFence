using System;
using System.Diagnostics;
using System.Threading.Tasks;
using CF.Core.Ports;

namespace CF.Adapters.Machine;

/// <summary>
/// A program that was started and has not finished within its time limit: the program, what was asked of it, its limit,
/// and the reads of its output, its error text and its input that may still be running.
/// </summary>
internal sealed class RunningProgram
{
    public Process Process { get; init; }

    public ProcessRequest Request { get; init; }

    public TimeSpan Limit { get; init; }

    public Task<string> Output { get; init; }

    public Task<string> Error { get; init; }

    public Task[] Tasks { get; init; }
}