using System;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A process runner that starts every process the way a hook is started: with the index the caller names in its
/// environment. What a request says of that variable wins, as it does over the environment of a real process.
/// </summary>
internal sealed class CallerIndexRunner : IProcessRunner
{
    private readonly IProcessRunner _inner;
    private readonly string _index;

    public CallerIndexRunner(IProcessRunner inner, string index)
    {
        _inner = inner;
        _index = index;
    }

    public ProcessResult Run(ProcessRequest request)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = _index };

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