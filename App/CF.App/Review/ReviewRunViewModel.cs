using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The run button of the Review screen and the block shown before a review: what the button says and does and how it looks, and
/// which of the states before a review takes the sheet. Everything is read from the screen's own model; when a value these depend
/// on changes there, they are all said to have changed.
/// </summary>
internal sealed partial class ReviewRunViewModel : ObservableObject
{
    private static string[] RefreshedNames { get; } = new string[]
    {
        nameof(Text),
        nameof(Name),
        nameof(ShowsIcon),
        nameof(IsMain),
        nameof(IsSecond),
        nameof(ShowsEmptyBlock),
        nameof(ShowsInBar),
        nameof(ShowsInBlock),
        nameof(ShowsRulesLine),
        nameof(ShowsReadyRules),
        nameof(ShowsResultEmpty),
        nameof(ShowsHeroEmpty),
        nameof(ShowsStagedChanged)
    };

    private static FrozenSet<string> WatchedNames { get; } = CreateWatchedNames();

    private readonly ReviewViewModel _model;
    private bool _busyInEmptyBlock;

    public ReviewRunViewModel(ReviewViewModel model)
    {
        _model = model;
        _model.PropertyChanged += OnModelChanged;
    }

    /// <summary>
    /// The look the button had when the review that runs started.
    /// </summary>
    private bool BusyIsMain { get; set; }

    /// <summary>
    /// "Reviewing" while a review runs, "Review again" when the result shown is of the choice shown, else "Review now".
    /// </summary>
    public string Text
    {
        get
        {
            if(_model.IsBusy)
                return "Reviewing";

            return _model.ResultMatches ? "Review again" : "Review now";
        }
    }

    /// <summary>
    /// The name a screen reader says for the button.
    /// </summary>
    public string Name
    {
        get
        {
            if(_model.IsBusy)
                return "Reviewing, busy";

            return Text;
        }
    }

    /// <summary>
    /// "Review now" keeps its shield; "Review again", the second button, has its words alone.
    /// </summary>
    public bool ShowsIcon
    {
        get
        {
            return !_model.IsBusy && !_model.ResultMatches;
        }
    }

    /// <summary>
    /// The main look: no result for the choice, and an incomplete review (which is no result either). While a review runs the
    /// button keeps the look it had when it was pressed.
    /// </summary>
    public bool IsMain
    {
        get
        {
            if(_model.IsBusy)
                return BusyIsMain;

            return !_model.ResultMatches || _model.Verdict.IsIncomplete;
        }
    }

    public bool IsSecond
    {
        get
        {
            return !IsMain;
        }
    }

    /// <summary>
    /// States before a review take the sheet: one block in the middle of the pane, in place of the verdict.
    /// </summary>
    public bool ShowsEmptyBlock
    {
        get
        {
            if(IsBusyInEmptyBlock())
                return true;

            return IsBeforeReview(_model.Verdict.Kind) && !_model.HasBanner;
        }
    }

    /// <summary>
    /// The block before a review holds the run button itself, so the review bar does not draw its own then.
    /// </summary>
    public bool ShowsInBar
    {
        get
        {
            if(IsBusyInEmptyBlock())
                return false;

            if(ShowsEmptyBlock && HoldsRunButton(_model.Verdict.Kind))
                return false;

            return !_model.Verdict.ShowsTryAgain;
        }
    }

    /// <summary>
    /// Whether the block before a review shows its own run button.
    /// </summary>
    public bool ShowsInBlock
    {
        get
        {
            return _model.Verdict.HasButton || IsBusyInEmptyBlock();
        }
    }

    /// <summary>
    /// The rules line stands in the block before a review, once the rules are read.
    /// </summary>
    public bool ShowsRulesLine
    {
        get
        {
            return ShowsEmptyBlock && _model.Verdict.Kind == VerdictKind.NoReview && _model.RulesLine.IsKnown;
        }
    }

    /// <summary>
    /// The rules line of the head of a staged result before a review, neutral: how many rules are on and how they act on a push.
    /// </summary>
    public bool ShowsReadyRules
    {
        get
        {
            return _model.Verdict.Kind == VerdictKind.StagedReady && _model.RulesLine.IsKnown;
        }
    }

    /// <summary>
    /// A state before a review of the staged changes takes the head of a result in the main column; the others take the block in
    /// the middle.
    /// </summary>
    public bool ShowsResultEmpty
    {
        get
        {
            return ShowsEmptyBlock && _model.Verdict.ShowsResultHead;
        }
    }

    public bool ShowsHeroEmpty
    {
        get
        {
            return ShowsEmptyBlock && !_model.Verdict.ShowsResultHead;
        }
    }

    /// <summary>
    /// The line that says the staged files are not the ones the review of the staged changes read.
    /// </summary>
    public bool ShowsStagedChanged
    {
        get
        {
            return _model.IsStagedChosen && _model.StagedChanged && _model.HasResult;
        }
    }

    /// <summary>
    /// Keeps where the button stands and how it looks as a review starts, so that it does not move while the review runs.
    /// </summary>
    public void Start()
    {
        _busyInEmptyBlock = ShowsEmptyBlock && _model.Verdict.HasButton;
        BusyIsMain = _busyInEmptyBlock || IsMain;
    }

    private void OnModelChanged(object sender, PropertyChangedEventArgs e)
    {
        if(e.PropertyName != null && WatchedNames.Contains(e.PropertyName))
            Refresh();
    }

    /// <summary>
    /// Says that every value here may have changed, so that what is bound to them reads them again.
    /// </summary>
    private void Refresh()
    {
        foreach(var name in RefreshedNames)
        {
            OnPropertyChanged(name);
        }

        PressCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Starts a review. While one runs the button stays enabled, and a press starts nothing.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanPress))]
    private void Press()
    {
        if(_model.CanRun)
            _model.RunCommand.Execute(null);
    }

    private bool CanPress()
    {
        return _model.IsBusy || _model.CanRun;
    }

    private bool IsBusyInEmptyBlock()
    {
        return _model.IsBusy && _busyInEmptyBlock;
    }

    /// <summary>
    /// The values of the screen's model these are read from. A change of the choice, of the result or of the folder named comes as
    /// a change of whether the result matches.
    /// </summary>
    private static FrozenSet<string> CreateWatchedNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        names.Add(nameof(ReviewViewModel.Verdict));
        names.Add(nameof(ReviewViewModel.StagedChanged));
        names.Add(nameof(ReviewViewModel.IsBusy));
        names.Add(nameof(ReviewViewModel.BannerText));
        names.Add(nameof(ReviewViewModel.RulesLine));
        names.Add(nameof(ReviewViewModel.ResultMatches));

        return names.ToFrozenSet(StringComparer.Ordinal);
    }

    private static bool IsBeforeReview(VerdictKind kind)
    {
        switch(kind)
        {
            case VerdictKind.NoReview:
            case VerdictKind.NoPush:
            case VerdictKind.NoRepository:
            case VerdictKind.StagedReady:
            case VerdictKind.StagedUnreadable:
            case VerdictKind.NothingStaged:
                return true;
            default:
                return false;
        }
    }

    private static bool HoldsRunButton(VerdictKind kind)
    {
        switch(kind)
        {
            case VerdictKind.NoReview:
            case VerdictKind.StagedReady:
            case VerdictKind.NothingStaged:
                return true;
            default:
                return false;
        }
    }
}