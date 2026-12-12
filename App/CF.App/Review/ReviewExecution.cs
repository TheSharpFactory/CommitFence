using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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

    public Task<ReviewRunOutcome> ExecuteAsync(ReviewKind kind, string target)
    {
        var work = new ReviewRunWork(this, kind, target);

        return Task.Run(work.Run);
    }

    /// <summary>
    /// Runs one review of the kind asked for. Each kind goes its own way: the push is looked up first, the staged changes are read
    /// from the index first, a folder is reviewed as the working folder holds it, and the unstaged changes go to the review at once,
    /// with nothing looked up before. The outcome names the kind it was run for.
    /// </summary>
    public ReviewRunOutcome Execute(ReviewKind kind, string target)
    {
        switch(kind)
        {
            case ReviewKind.Push:
                return ExecutePush();
            case ReviewKind.Staged:
                return ExecuteStaged();
            case ReviewKind.Folder:
                return ExecuteFolder(target);
            case ReviewKind.Unstaged:
                return ExecuteUnstaged();
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of review.");
        }
    }

    private ReviewRunOutcome ExecutePush()
    {
        var answer = _review.FindPushScope(_folder.FolderPath);

        if(answer.Scope == null)
            return new ReviewRunOutcome(answer, null, null, new Dictionary<Finding, RuleInfo>()) { Kind = ReviewKind.Push };

        return Review(answer, answer.Scope.WithSource(ReviewSource.App), ReviewKind.Push);
    }

    private ReviewRunOutcome ExecuteFolder(string target)
    {
        return Review(null, ReviewScope.ForWholeFolder(target), ReviewKind.Folder);
    }

    private ReviewRunOutcome ExecuteStaged()
    {
        var staged = _review.FindStaged(_folder.FolderPath);
        var ran = Review(null, ReviewScope.ForStaged().WithSource(ReviewSource.App), ReviewKind.Staged);

        if(ran.Result == null)
            return ran;

        return ran with { Staged = staged };
    }

    /// <summary>
    /// One call to the review, with the scope of the unstaged changes. Neither the index nor the push is looked up before it: what
    /// the result says comes from that one call alone.
    /// </summary>
    private ReviewRunOutcome ExecuteUnstaged()
    {
        return Review(null, ReviewScope.ForUnstaged().WithSource(ReviewSource.App), ReviewKind.Unstaged);
    }

    /// <summary>
    /// Asks the body for the review of a scope. A settings file that cannot be used, or a target that cannot be, comes back as the
    /// problem the banner shows, and the result is then null.
    /// </summary>
    private ReviewRunOutcome Review(PushScopeAnswer answer, ReviewScope scope, ReviewKind kind)
    {
        try
        {
            var result = _review.ReviewChanges(_folder.FolderPath, scope, null);

            return new ReviewRunOutcome(answer, result, null, RulesBehind(result)) { Kind = kind };
        }
        catch(SettingsException exception)
        {
            var shown = SettingsFileName.Default + " (in the working folder)";

            return new ReviewRunOutcome(answer, null, SettingsFileName.FormatError(shown, exception), new Dictionary<Finding, RuleInfo>()) { Kind = kind };
        }
        catch(ReviewTargetException exception)
        {
            return new ReviewRunOutcome(answer, null, exception.Message, new Dictionary<Finding, RuleInfo>()) { Kind = kind };
        }
    }

    private static Dictionary<Finding, RuleInfo> RulesBehind(ReviewResult result)
    {
        var infos = new Dictionary<Finding, RuleInfo>();

        foreach(var finding in result.Findings)
        {
            var rule = result.RuleOf(finding);

            var definition = rule == null ? null : rule.Team;
            var fileRule = rule == null ? null : rule.File;

            if(definition != null)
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
            else if(fileRule != null)
            {
                infos[finding] = new RuleInfo(new RuleInfoParts
                {
                    Source = finding.Source,
                    Title = fileRule.Title == null ? string.Empty : fileRule.Title,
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