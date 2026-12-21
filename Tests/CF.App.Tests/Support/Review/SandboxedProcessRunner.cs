using System;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// Starts what the product asks for with a test repository's environment under what the request sets itself, so git and the
/// language never read the machine's settings.
/// </summary>
internal sealed class SandboxedProcessRunner : IProcessRunner
{
    private readonly IProcessRunner _inner;
    private readonly IReadOnlyDictionary<string, string> _environment;

    public SandboxedProcessRunner(IProcessRunner inner, IReadOnlyDictionary<string, string> environment)
    {
        _inner = inner;
        _environment = environment;
    }

    public ProcessResult Run(ProcessRequest request)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var variable in _environment)
        {
            environment[variable.Key] = variable.Value;
        }

        if(request.Environment != null)
        {
            foreach(var variable in request.Environment)
            {
                environment[variable.Key] = variable.Value;
            }
        }

        return _inner.Run(new ProcessRequest
        {
            FileName = request.FileName,
            Arguments = request.Arguments,
            WorkingFolder = request.WorkingFolder,
            Environment = environment,
            StandardInput = request.StandardInput,
            TimeLimit = request.TimeLimit
        });
    }
}