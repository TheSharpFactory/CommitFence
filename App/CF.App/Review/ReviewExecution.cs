using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Prompts;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>
/// Runs the review the screen asks for through the body, off the window's thread, and answers with what came back: the push it
/// found, the result with the rule behind each finding, or the problem that stopped it.
/// </summary>
internal sealed class ReviewExecution
{
    private readonly IReviewService _review;
    private readonly OpenedFolder _folder;

    public ReviewExecution(IReviewService review, OpenedFolder folder)
    {
        _review = review;
        _folder = folder;
    }

    public ReviewRunOutcome Execute(ReviewKind kind, string target)
    {
        if(kind == ReviewKind.Staged)
            return ExecuteStaged();

        var isFolder = kind == ReviewKind.Folder;
        var answer = isFolder ? null : _review.FindPushScope(_folder.FolderPath);

        if(answer != null && answer.Scope == null)
            return new ReviewRunOutcome(answer, null, null, new Dictionary<Finding, RuleInfo>());

        var scope = answer?.Scope?.WithSource(ReviewSource.App) ?? ReviewScope.ForWholeFolder(target);

        try
        {
            var result = _review.ReviewChanges(_folder.FolderPath, scope, null);

            return new ReviewRunOutcome(answer, result, null, RulesBehind(result));
        }
        catch(SettingsException exception)
        {
            var shown = SettingsFileName.Default + " (in the tree under review)";

            return new ReviewRunOutcome(answer, null, SettingsFileName.FormatError(shown, exception), new Dictionary<Finding, RuleInfo>());
        }
        catch(ReviewTargetException exception)
        {
            return new ReviewRunOutcome(answer, null, exception.Message, new Dictionary<Finding, RuleInfo>());
        }
    }

    private ReviewRunOutcome ExecuteStaged()
    {
        var staged = _review.FindStaged(_folder.FolderPath);

        try
        {
            var result = _review.ReviewChanges(_folder.FolderPath, ReviewScope.ForStaged().WithSource(ReviewSource.App), null);

            return new ReviewRunOutcome(null, result, null, RulesBehind(result)) { Staged = staged };
        }
        catch(SettingsException exception)
        {
            var shown = SettingsFileName.Default + " (in the tree under review)";

            return new ReviewRunOutcome(null, null, SettingsFileName.FormatError(shown, exception), new Dictionary<Finding, RuleInfo>());
        }
        catch(ReviewTargetException exception)
        {
            return new ReviewRunOutcome(null, null, exception.Message, new Dictionary<Finding, RuleInfo>());
        }
    }

    private static Dictionary<Finding, RuleInfo> RulesBehind(ReviewResult result)
    {
        var infos = new Dictionary<Finding, RuleInfo>();

        foreach(var finding in result.Findings)
        {
            var rule = result.RuleOf(finding);

            if(rule?.Team is { } definition)
            {
                infos[finding] = new RuleInfo(new RuleInfoParts
                {
                    Source = finding.Source,
                    Title = definition.Title,
                    CanOpen = true,
                    Sentence = SentencePieceViewModel.Of(definition),
                    Prompt = PromptRule.Of(definition),
                    FileRule = null,
                    Why = definition.Why
                });
            }
            else if(rule?.File is { } fileRule)
            {
                infos[finding] = new RuleInfo(new RuleInfoParts
                {
                    Source = finding.Source,
                    Title = fileRule.Title ?? string.Empty,
                    CanOpen = true,
                    Sentence = null,
                    Prompt = PromptRule.Of(fileRule),
                    FileRule = fileRule
                });
            }
            else
            {
                infos[finding] = new RuleInfo(new RuleInfoParts
                {
                    Source = finding.Source,
                    Title = string.Empty,
                    CanOpen = false,
                    Sentence = null
                });
            }
        }

        return infos;
    }
}