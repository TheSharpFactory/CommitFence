using System;
using System.Threading.Tasks;
using CF.Core.Changes;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>
/// Looks for the push again while nothing is reviewed, or at the index while the staged changes are chosen, off the window's
/// thread. Only the newest lookup changes the screen: a later lookup or a review that starts supersedes it.
/// </summary>
internal sealed class ReviewLookup
{
    private readonly ReviewViewModel _model;
    private readonly IReviewService _review;
    private readonly OpenedFolder _folder;
    private string _stagedTree = string.Empty;
    private string _stagedBase = string.Empty;
    private int _generation;

    public ReviewLookup(ReviewViewModel model, IReviewService review, OpenedFolder folder)
    {
        _model = model;
        _review = review;
        _folder = folder;
    }

    /// <summary>
    /// Looks again and answers what kind of verdict this lookup put on the screen, or nothing when it put none (it was superseded
    /// by another lookup, or there was nothing to change).
    /// </summary>
    public async Task<VerdictKind?> LookAgainAsync()
    {
        if(_model.IsRunning || _model.IsFolderChosen || !_folder.InsideRepository)
            return null;

        if(_model.IsStagedChosen)
            return await LookAtIndexAsync();

        if(_model.HasResult)
            return null;

        _generation++;

        var generation = _generation;
        var answer = await Task.Run(FindPushScope);

        if(generation != _generation || _model.IsRunning || _model.IsFolderChosen || _model.HasResult)
            return null;

        _model.Verdict = VerdictOf(answer);

        return _model.Verdict.Kind;
    }

    /// <summary>
    /// Makes every lookup still running change nothing when it ends.
    /// </summary>
    public void Supersede()
    {
        _generation++;
    }

    /// <summary>
    /// Keeps the trees a review of the staged changes read, so that a later look at the index can tell that they changed.
    /// </summary>
    public void RememberStaged(ReviewResult result)
    {
        _stagedTree = result.TreeReviewed;
        _stagedBase = result.BaseTreeReviewed;
    }

    /// <summary>
    /// Looks at the index while the staged changes are chosen: before a review it says how many files are staged, or that nothing is;
    /// after one it notices that the staged files are not the ones the review read.
    /// </summary>
    private async Task<VerdictKind?> LookAtIndexAsync()
    {
        _generation++;

        var generation = _generation;
        var answer = await Task.Run(FindStaged);

        if(generation != _generation || _model.IsRunning || !_model.IsStagedChosen)
            return null;

        if(_model.HasResult)
        {
            _model.StagedChanged = answer.Reason.Length == 0 && HasIndexChanged(answer);
            return null;
        }

        _model.Verdict = ReviewVerdicts.StagedBlank(answer);

        return _model.Verdict.Kind;
    }

    private bool HasIndexChanged(StagedAnswer answer)
    {
        if(!string.Equals(answer.IndexTree, _stagedTree, StringComparison.Ordinal))
            return true;

        return !string.Equals(answer.BaseTree, _stagedBase, StringComparison.Ordinal);
    }

    private PushScopeAnswer FindPushScope()
    {
        return _review.FindPushScope(_folder.FolderPath);
    }

    private StagedAnswer FindStaged()
    {
        return _review.FindStaged(_folder.FolderPath);
    }

    private static VerdictViewModel VerdictOf(PushScopeAnswer answer)
    {
        if(answer.HasPush)
            return ReviewVerdicts.Starting();

        return ReviewVerdicts.NoPush(answer);
    }
}