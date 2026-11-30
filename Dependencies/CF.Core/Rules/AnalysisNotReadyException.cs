using System;

namespace CF.Core.Rules;

/// <summary>
/// The analysis of code cannot run on this machine, for a reason a person can read.
/// </summary>
public sealed class AnalysisNotReadyException : Exception
{
    /// <summary>
    /// Creates the exception with the plain reason.
    /// </summary>
    /// <param name="message">Why the analysis cannot run.</param>
    public AnalysisNotReadyException(string message)
        : base(message)
    {
    }
}