using System;
using System.Globalization;
using System.Threading.Tasks;
using CF.Core.Ports;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// "Check again" and "Try again" of the Review screen: they read the index again while the staged changes are chosen and say what
/// they found. The reading itself is the screen's lookup; this keeps the note beside the button and the busy state of the button.
/// </summary>
internal sealed partial class ReviewCheckViewModel : ObservableObject
{
    private readonly ReviewViewModel _model;
    private readonly ReviewLookup _lookup;
    private readonly IClock _clock;

    public ReviewCheckViewModel(ReviewViewModel model, ReviewLookup lookup, IClock clock)
    {
        _model = model;
        _lookup = lookup;
        _clock = clock;
    }

    /// <summary>
    /// What "Check again" found when the index is still empty: said once to a screen reader, and shown beside the button. Empty at
    /// every other time: any ordinary refresh and any change of scope clears it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string Note { get; set; } = string.Empty;

    /// <summary>
    /// Whether the index is being read again, from "Check again" or "Try again": the button keeps its place and says so.
    /// </summary>
    [ObservableProperty]
    public partial bool IsChecking { get; private set; }

    public bool HasNote
    {
        get
        {
            return Note.Length > 0;
        }
    }

    /// <summary>
    /// Raised when "Check again" has read the index again: the action that now leads has the keyboard, since the button that was
    /// pressed may be gone.
    /// </summary>
    public event Action<VerdictKind> CheckedAgain;

    /// <summary>
    /// Looks at the index again, from the button of the block that says nothing is staged (or "Try again" when it could not be read),
    /// and says what it found: still nothing staged, files that can be reviewed now ("Review now"), or why the index could not be read.
    /// </summary>
    [RelayCommand]
    private async Task AgainAsync()
    {
        var before = _model.Verdict.Kind;
        var applied = (VerdictKind?)null;

        Note = string.Empty;
        IsChecking = true;

        try
        {
            applied = await _lookup.LookAgainAsync();

            if(applied.HasValue && applied.Value == VerdictKind.NothingStaged)
                Note = StillNothingStaged();
        }
        finally
        {
            IsChecking = false;
        }

        if(MovesKeyboard(before, applied) && CheckedAgain != null)
            CheckedAgain(applied.Value);
    }

    private string StillNothingStaged()
    {
        var time = _clock.Now.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

        return $"Still nothing staged, {time}.";
    }

    /// <summary>
    /// Only the check whose answer is on the screen moves the keyboard; one that was superseded or changed nothing leaves it where it
    /// is, and the answer that changes nothing is announced where it stands.
    /// </summary>
    private static bool MovesKeyboard(VerdictKind before, VerdictKind? applied)
    {
        if(!applied.HasValue)
            return false;

        return before != VerdictKind.NothingStaged || applied.Value != VerdictKind.NothingStaged;
    }
}