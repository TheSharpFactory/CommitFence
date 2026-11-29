using CF.Core.Findings;
using CF.Core.Prompts;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>Finds the rule of a finding of one review, as a prompt describes it.</summary>
internal sealed class PromptRuleLookup
{
    private readonly ReviewResult _result;

    public PromptRuleLookup(ReviewResult result)
    {
        _result = result;
    }

    public PromptRule Describe(Finding finding)
    {
        var rule = _result.RuleOf(finding);

        if(rule == null)
            return null;

        if(rule.Team != null)
            return PromptRule.Of(rule.Team);

        if(rule.File == null)
            return null;

        return PromptRule.Of(rule.File);
    }
}