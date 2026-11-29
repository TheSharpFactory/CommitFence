using CF.Core.Fixes;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// Waits for the fix of one finding of a review: the session records which findings the fix covered, and the screen shows it when
/// that review is still the one shown.
/// </summary>
internal sealed class FindingFixWatch
{
    private readonly ReviewFindingRows _rows;
    private readonly ReviewFixSession _session;
    private readonly string _tree;
    private readonly ReviewResult _result;

    public FindingFixWatch(ReviewFindingRows rows, ReviewFixSession session, string tree, ReviewResult result)
    {
        _rows = rows;
        _session = session;
        _tree = tree;
        _result = result;
    }

    public void OnFixFinished(FindingViewModel completed, Fix fix)
    {
        var covered = _session.RecordFix(fix, _tree, _result);

        _rows.ShowFix(completed, covered, _result);
    }
}