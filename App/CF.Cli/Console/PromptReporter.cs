using System;
using System.IO;
using CF.Core.Changes;
using CF.Core.Prompts;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// Writes a prompt using the rules and source from the completed review, worded for what the review looked at: a review of
/// the unstaged changes says so, every other review keeps the wording of a review before a push.
/// </summary>
internal sealed class PromptReporter
{
    private readonly TextWriter _output;

    public PromptReporter(TextWriter output)
    {
        _output = output;
    }

    public void Write(ReviewResult result)
    {
        var request = new ReviewPromptRequest
        {
            Findings = result.Findings,
            SourceOf = result.SourceOf,
            RuleOf = new PromptRuleLookup(result).Describe,
            IsIncomplete = result.Outcome == ReviewOutcome.Incomplete,
            Coverage = result.Coverage,
            Scope = ScopeOf(result)
        };
        var prompt = AgentPrompt.ForReview(request);

        _output.Write(prompt.Replace("\n", Environment.NewLine) + Environment.NewLine);
    }

    // a result that names no scope is worded as the prompt always was: for a review before a push
    private static ScopeKind ScopeOf(ReviewResult result)
    {
        if(!result.Scope.HasValue)
            return ScopeKind.Push;

        return result.Scope.Value;
    }
}