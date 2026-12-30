using System.Collections.Generic;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// The result of the unstaged changes that stays in view while they are reviewed again: which result it is, the words that say so,
/// and the pause of its findings' copy buttons and fixes until the run ends.
/// </summary>
internal sealed class UnstagedRerun
{
    private static string UntilThisOneFinishes { get; } = " until this one finishes. Copying and fixes are paused.";

    private ReviewResult _result;
    private IReadOnlyList<FileGroupViewModel> _groups = new List<FileGroupViewModel>();

    /// <summary>
    /// The start of the words, which is also the cue in the bar: "Showing the review from 10:42", or "Showing the earlier review" when
    /// the time is not known; empty while nothing is held.
    /// </summary>
    public string Cue { get; private set; } = string.Empty;

    /// <summary>The whole line of the strip; empty while nothing is held.</summary>
    public string Text
    {
        get
        {
            return Cue.Length == 0 ? string.Empty : Cue + UntilThisOneFinishes;
        }
    }

    /// <summary>
    /// Holds what the page showed as a run of a kind started, and pauses what would hand its findings over or change the files they
    /// were read from. A first run, or a run of another kind, holds nothing.
    /// </summary>
    /// <param name="kind">The kind of review the run is of.</param>
    /// <param name="state">What the page showed when the run started.</param>
    /// <param name="reviewedAt">The time that result was reviewed, as hours and minutes; empty when it is not known.</param>
    public void Hold(ReviewKind kind, ReviewState state, string reviewedAt)
    {
        if(kind != ReviewKind.Unstaged || !state.HasResult || state.Result == null)
            return;

        _result = state.Result;
        _groups = state.FileGroups;
        Cue = string.IsNullOrEmpty(reviewedAt) ? "Showing the earlier review" : $"Showing the review from {reviewedAt}";
        PauseFindings(true);
    }

    /// <summary>
    /// Ends the hold: the findings answer by their usual rules again, whether the outcome of the run replaces them or they stay. It
    /// changes nothing when nothing is held.
    /// </summary>
    public void Release()
    {
        PauseFindings(false);
        _result = null;
        _groups = new List<FileGroupViewModel>();
        Cue = string.Empty;
    }

    /// <summary>Whether the result the page shows is the one held.</summary>
    public bool IsHeld(ReviewResult shown)
    {
        return _result != null && ReferenceEquals(shown, _result);
    }

    private void PauseFindings(bool paused)
    {
        foreach(var group in _groups)
        {
            foreach(var finding in group.Findings)
            {
                finding.IsPausedForRerun = paused;
            }
        }
    }
}