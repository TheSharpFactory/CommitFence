using System;
using System.IO;
using CF.Core.Prompts;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>Writes a prompt using the rules and source from the completed review.</summary>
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
            Coverage = result.Coverage
        };
        var prompt = AgentPrompt.ForReview(request);

        _output.Write(prompt.Replace("\n", Environment.NewLine) + Environment.NewLine);
        if(result.MadeNoBuild)
        {
            foreach(var skipped in result.Skipped)
            {
                _output.WriteLine(skipped);
            }
        }
    }
}