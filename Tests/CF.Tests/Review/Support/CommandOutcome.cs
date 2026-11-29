using System;
using CF.Core.Review;

namespace CF.Tests.Review.Support;

/// <summary>
/// What a command printed and how it ended.
/// </summary>
internal sealed record CommandOutcome(ExitCode ExitCode, string Output, string Error)
{
    public string Text
    {
        get { return Output + Environment.NewLine + Error; }
    }
}