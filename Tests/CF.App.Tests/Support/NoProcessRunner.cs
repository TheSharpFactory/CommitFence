using System;
using CF.Core.Ports;

namespace CF.App.Tests.Support;

/// <summary>
/// A process runner that must never be asked: the tests of the app start no process.
/// </summary>
internal sealed class NoProcessRunner : IProcessRunner
{
    public ProcessResult Run(ProcessRequest request)
    {
        throw new InvalidOperationException("A test of the app started a process: " + request.FileName);
    }
}