using System;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A scripted route pairing a request predicate with its response handler.
/// </summary>
internal sealed class ScriptedProcessRoute
{
    public ScriptedProcessRoute(Func<ProcessRequest, bool> matches, Func<ProcessRequest, ProcessResult> answer)
    {
        Matches = matches;
        Answer = answer;
    }

    public Func<ProcessRequest, bool> Matches { get; }

    public Func<ProcessRequest, ProcessResult> Answer { get; }
}