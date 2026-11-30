using System;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A process runner that stands for a machine where nothing may be started: asking it to run a process is a mistake.
/// </summary>
internal sealed class NoProcessRunner : IProcessRunner
{
    public ProcessResult Run(ProcessRequest request)
    {
        throw new InvalidOperationException("a process was started: " + request.FileName);
    }
}