using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using CF.App.Shell;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The Review screen: the bar with its choice and run button, the verdict, the panel (the files of a push, of the staged or the
/// unstaged changes, or the count by rule of a folder) and the files with their findings. It holds no logic of the product: the
/// body finds the scope and reviews it, this shows the answer. The review runs off the window's thread; the window stays usable and
/// a second press starts nothing. Each kind of review keeps its last result while the program runs; moving the choice starts
/// nothing, and a run's outcome belongs to the kind that was chosen when it started.
/// </summary>
internal sealed partial class ReviewViewModel : ObservableObject
{
    private readonly ReviewItemList _items;
    private readonly ReviewResultPresenter _presenter;
    private readonly ReviewExecution _execution;
    private bool _itemsPaused;

    private readonly OpenedFolder _folder;
    private readonly ErrorReport _errors;
    private readonly ReviewLookup _lookup;
    private readonly ReviewFindingRows _rows;
    private readonly ReviewStates _states = new ReviewStates();
    private readonly UnstagedRerun _rerun = new UnstagedRerun();
    private ReviewResult _result;
    private Dictionary<Finding, RuleInfo> _ruleInfos = new Dictionary<Finding, RuleInfo>();
    private string _resultTarget = string.Empty;
    private string _resultLabel = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCopyAll))]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    public partial VerdictViewModel Verdict { get; set; }

    /// <summary>
    /// The staged files are not the ones the review of the staged changes read: the run button says "Review now" and a line says so.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResultMatches))]
    public partial bool StagedChanged { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCopyAll))]
    public partial bool HasResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBanner))]
    public partial string BannerText { get; set; }

    /// <summary>
    /// Whether the banner is about the settings file, so that it offers to open that file. An error nobody expected is not.
    /// </summary>
    [ObservableProperty]
    public partial bool BannerOffersSettingsFile { get; set; }

    /// <summary>
    /// What the review could not check, as the list under the verdict.
    /// </summary>
    [ObservableProperty]
    public partial ReviewReasonsViewModel Reasons { get; set; } = ReviewReasonsViewModel.None();

    /// <summary>
    /// What a push would meet in numbers: the rules that are on, as the filter of Rules counts them. Not known while the rules are
    /// not read.
    /// </summary>
    [ObservableProperty]
    public partial RulesLineViewModel RulesLine { get; set; } = new RulesLineViewModel(null);

    /// <summary>
    /// The one line a review with no findings says in the main column; the files themselves are in the panel.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCleanPush))]
    public partial string CleanPushLine { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFiles))]
    public partial IReadOnlyList<FileGroupViewModel> FileGroups { get; set; } = new List<FileGroupViewModel>();

    /// <summary>
    /// The Files panel of the review shown.
    /// </summary>
    [ObservableProperty]
    public partial ReviewPanelViewModel Panel { get; set; } = ReviewPanelViewModel.None();

    [ObservableProperty]
    public partial string FilesLine { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OpenAllText { get; set; } = "Open all";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockingText), nameof(HasBlocking))]
    public partial int BlockingCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFolderChosen), nameof(IsUnstagedChosen))]
    public partial ReviewChoiceViewModel SelectedChoice { get; set; }

    /// <summary>
    /// A rerun of the unstaged changes is under way and the page still shows the result before it: the strip under the busy bar
    /// says so, and the result's copy buttons and fixes wait for the run to end.
    /// </summary>
    [ObservableProperty]
    public partial bool ShowsPreviousUnstagedResult { get; private set; }

    /// <summary>
    /// The words of that strip, with the time the shown result was reviewed; empty while no rerun holds a result.
    /// </summary>
    [ObservableProperty]
    public partial string PreviousUnstagedResultText { get; private set; } = string.Empty;

    /// <summary>
    /// The start of that strip's words, up to " until", for the cue in the bar that stays in view while the page scrolls: "Showing
    /// the review from 10:42", or "Showing the earlier review"; empty while no rerun holds a result.
    /// </summary>
    [ObservableProperty]
    public partial string PreviousUnstagedResultCue { get; private set; } = string.Empty;

    public ReviewViewModel(ReviewParts parts)
    {
        var folder = parts.Folder;

        _errors = parts.Errors;
        _lookup = new ReviewLookup(this, parts.Review, folder);
        _rows = new ReviewFindingRows(this, folder, parts.Fixes, parts.ShowRule);
        Run = new ReviewRunViewModel(this);
        Check = new ReviewCheckViewModel(this, _lookup, parts.Clock);
        RuleCount = new ReviewRuleCountViewModel(this);
        Pane = new ReviewPaneViewModel(this);
        Picker = new FolderPickerViewModel(this, folder);
        _folder = folder;
        CopyAll = new CopyButtonViewModel(new CopyButtonParts
        {
            Label = "Copy all as a prompt",
            Text = BuildAllPrompt,
            Clipboard = CurrentClipboard
        });
        _items = new ReviewItemList(new ReviewHeadViewModel(this), new ReviewTailViewModel(this));
        _presenter = new ReviewResultPresenter(_rows, new ReviewVerdicts(parts.Clock), OpenDoctorFromReview, ShowFile);
        _execution = new ReviewExecution(parts.Review, folder);
        Choices = new List<ReviewChoiceViewModel>
        {
            new ReviewChoiceViewModel("The push", "branch", true),
            new ReviewChoiceViewModel("Staged changes", "staged", true),
            new ReviewChoiceViewModel("A folder", "folder", true),
            new ReviewChoiceViewModel("Unstaged changes", "unstaged", true)
        };
        SelectedChoice = Choices[0];
        Verdict = folder.InsideRepository ? ReviewVerdicts.Starting() : VerdictViewModel.Blank(VerdictKind.NoRepository, "No repository open", "Open a folder inside a git repository to review what a push would send.");
    }

    /// <summary>
    /// The run button and the block shown before a review.
    /// </summary>
    public ReviewRunViewModel Run { get; }

    /// <summary>
    /// "Check again" and "Try again", which read the index again while the staged changes are chosen.
    /// </summary>
    public ReviewCheckViewModel Check { get; }

    /// <summary>
    /// The count by rule of a folder review, and the rule chosen in it.
    /// </summary>
    public ReviewRuleCountViewModel RuleCount { get; }

    /// <summary>
    /// How the Files panel stands: beside the sheet, or inside it in one pane.
    /// </summary>
    public ReviewPaneViewModel Pane { get; }

    /// <summary>
    /// The page as one flat list: the head, then each file's line followed by its findings while it is open, then the tail.
    /// </summary>
    public ObservableCollection<ReviewListItemViewModel> Items
    {
        get { return _items.Items; }
    }

    /// <summary>
    /// Raised when a file of the panel asks to be brought to the top of the sheet.
    /// </summary>
    public event Action<FileGroupViewModel> FileRevealRequested;

    public event Action<FindingViewModel> FindingFocusRequested;

    /// <summary>
    /// Raised when the banner asks to open the settings file in the program the system uses for it.
    /// </summary>
    public event Action<string> OpenFileRequested;

    /// <summary>
    /// "Open Doctor" on a reason that says the machine is not ready: the window shows the Doctor screen.
    /// </summary>
    public event Action OpenDoctorRequested;

    public event Action<string, int> OpenLineRequested;

    /// <summary>
    /// Where the copy buttons put their text: the window gives the system's clipboard.
    /// </summary>
    public ITextClipboard Clipboard { get; set; }

    /// <summary>
    /// The button of the verdict's first line: the prompt for the review as shown.
    /// </summary>
    public CopyButtonViewModel CopyAll { get; }

    /// <summary>
    /// Whether the review as shown has findings or coverage problems to hand over.
    /// </summary>
    public bool CanCopyAll
    {
        get
        {
            return HasResult && _result != null && PromptOfShown().HasAnything();
        }
    }

    public IReadOnlyList<ReviewChoiceViewModel> Choices { get; }

    /// <summary>
    /// The fixes applied since the last review ran.
    /// </summary>
    public AppliedFixesViewModel AppliedFixes { get; } = new AppliedFixesViewModel();

    /// <summary>
    /// The picker of the folder review: what the review is of, and the list that opens under its button.
    /// </summary>
    public FolderPickerViewModel Picker { get; }

    /// <summary>
    /// The folder or project file the folder review is of, as a whole path; empty for the whole repository.
    /// </summary>
    public string FolderPath
    {
        get { return Picker.Target; }
    }

    public bool IsFolderChosen
    {
        get
        {
            return ReferenceEquals(SelectedChoice, Choices[2]);
        }
    }

    public bool IsStagedChosen
    {
        get
        {
            return ReferenceEquals(SelectedChoice, Choices[1]);
        }
    }

    /// <summary>
    /// The unstaged changes are chosen: nothing is looked up for them before Run.
    /// </summary>
    public bool IsUnstagedChosen
    {
        get
        {
            return ReferenceEquals(SelectedChoice, Choices[3]);
        }
    }

    /// <summary>
    /// The editor that opens a file at a line, when the window found one: the words of the button on a finding's code.
    /// </summary>
    public string EditorName { get; set; }

    public bool CanRun
    {
        get
        {
            return !IsBusy && _folder.InsideRepository && Verdict.Kind != VerdictKind.NothingStaged;
        }
    }

    /// <summary>
    /// Whether the result on the page is of the choice shown: for a folder, of the folder now named on the button.
    /// </summary>
    public bool ResultMatches
    {
        get
        {
            return HasResult && !(IsStagedChosen && StagedChanged) && (!IsFolderChosen || string.Equals(_resultTarget, FolderPath, StringComparison.Ordinal));
        }
    }

    public bool HasCleanPush
    {
        get
        {
            return CleanPushLine.Length > 0;
        }
    }

    public bool HasBanner
    {
        get
        {
            return BannerText != null;
        }
    }

    public bool HasFiles
    {
        get
        {
            return FileGroups.Count > 0;
        }
    }

    public bool HasBlocking
    {
        get
        {
            return BlockingCount > 0;
        }
    }

    /// <summary>
    /// The tooltip of the count on the rail while it shows.
    /// </summary>
    public string BlockingText
    {
        get
        {
            return BlockingCount == 1 ? "1 finding blocks the last push" : $"{BlockingCount} findings block the last push";
        }
    }

    /// <summary>
    /// The kind of review the choice names.
    /// </summary>
    public ReviewKind ChosenKind
    {
        get
        {
            return KindOf(SelectedChoice);
        }
    }

    /// <summary>
    /// The folder that is open: where the system's dialogs open.
    /// </summary>
    public string FolderRoot
    {
        get
        {
            return _folder.FolderPath;
        }
    }

    /// <summary>
    /// Whether a review is running, from the press of the button until its result is shown.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Takes the keyboard's Escape: it closes the picker, or else ends a rule chosen. Returns whether it did anything.
    /// </summary>
    public bool EscapePressed()
    {
        if(Picker.IsOpen)
        {
            Picker.IsOpen = false;
            return true;
        }

        return RuleCount.ClearChoice();
    }

    /// <summary>
    /// Looks for the push again while nothing is reviewed: a branch without a remote says so, and a branch with one says that
    /// no review has been made yet.
    /// </summary>
    public async Task RefreshAsync()
    {
        Check.Note = string.Empty;
        await _lookup.LookAgainAsync();
    }

    /// <summary>
    /// "Open Doctor", beside "Try again" when the index could not be read.
    /// </summary>
    [RelayCommand]
    private void OpenDoctorFromReview()
    {
        var requested = OpenDoctorRequested;

        if(requested != null)
            requested();
    }

    /// <summary>
    /// Names the folder or project file the folder review is of (an empty path is the whole repository). Nothing is started: the run
    /// button says "Review now".
    /// </summary>
    public void UseTarget(string path)
    {
        Picker.Use(path);
        NotifyRunButton();
    }

    partial void OnSelectedChoiceChanged(ReviewChoiceViewModel oldValue, ReviewChoiceViewModel newValue)
    {
        if((object)oldValue == null)
            return;

        _states.Save(KindOf(oldValue), Capture());
        _lookup.Supersede();
        Picker.IsOpen = false;
        Check.Note = string.Empty;
        var kind = KindOf(newValue);

        ShowState(KeptOrBlank(kind));
        Pane.RefreshName();
        if(LooksUpWhenChosen(kind))
            _ = RefreshAsync();
    }

    /// <summary>
    /// The push and the staged changes are looked up when they are chosen; a folder and the unstaged changes are read only by Run.
    /// </summary>
    private static bool LooksUpWhenChosen(ReviewKind kind)
    {
        return kind == ReviewKind.Push || kind == ReviewKind.Staged;
    }

    /// <summary>
    /// "Review staged changes instead", in the head of an unstaged review that found nothing: moves the choice to the staged changes
    /// and starts no review.
    /// </summary>
    [RelayCommand]
    private void ReviewStagedInstead()
    {
        if(!IsBusy)
            SelectedChoice = Choices[1];
    }

    private void NotifyRunButton()
    {
        OnPropertyChanged(nameof(ResultMatches));
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        if(IsRunning || !CanRun)
            return;

        Run.Start();
        IsRunning = true;
        AppliedFixes.Reset();
        _lookup.Supersede();
        IsBusy = true;
        RunCommand.NotifyCanExecuteChanged();
        var prior = Capture();
        var kind = ChosenKind;
        var target = FolderPath;

        BannerText = null;
        Picker.IsOpen = false;
        HoldForRerun(kind, prior);
        Verdict = kind == ReviewKind.Unstaged ? ReviewVerdicts.UnstagedRunning() : VerdictViewModel.Running();
        try
        {
            var ran = await _execution.ExecuteAsync(kind, target);

            ReleaseAfterRerun();
            ShowOutcome(kind, ran, prior, target);
        }
        catch(Exception exception)
        {
            ReleaseAfterRerun();
            var report = _errors.Record(exception, "The review failed unexpectedly.");

            ShowOrKeep(kind, ReviewResultPresenter.Refused(StateOf(kind), prior, report, false));
        }
        finally
        {
            IsRunning = false;
            IsBusy = false;
            RunCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void ToggleAll()
    {
        var open = !ReviewFindingRows.HasOpenGroup(FileGroups);

        _itemsPaused = true;
        foreach(var group in FileGroups)
        {
            group.IsOpen = open;
        }

        _itemsPaused = false;
        _items.Sync(FileGroups);
    }

    [RelayCommand]
    private void OpenSettingsFile()
    {
        var requested = OpenFileRequested;

        if(requested != null)
            requested(_folder.SettingsPath);
    }

    /// <summary>
    /// Shows the folder result again for the rule now chosen in the count by rule, or for all.
    /// </summary>
    public void ShowRuleChosen()
    {
        if(_result != null)
            ShowState(_presenter.Filter(Capture(), RuleCount));
    }

    /// <summary>
    /// Whether this result is the one the page shows, with no review running.
    /// </summary>
    public bool IsShowing(ReviewResult result)
    {
        return ReferenceEquals(_result, result) && !IsRunning;
    }

    /// <summary>
    /// Asks the window to open a file at a line.
    /// </summary>
    public void OpenLine(string path, int line)
    {
        if(OpenLineRequested != null)
            OpenLineRequested(path, line);
    }

    /// <summary>
    /// Asks the window to give the keyboard to a finding.
    /// </summary>
    public void FocusFinding(FindingViewModel finding)
    {
        if(FindingFocusRequested != null)
            FindingFocusRequested(finding);
    }

    private ReviewState Capture()
    {
        return new ReviewState
        {
            Verdict = Verdict,
            HasResult = HasResult,
            FileGroups = FileGroups,
            Panel = Panel,
            FilesLine = FilesLine,
            RuleRows = RuleCount.Rows,
            RulesHead = RuleCount.Head,
            ChosenRule = RuleCount.ChosenRule,
            ShowAllText = RuleCount.ShowAllText,
            Result = _result,
            RuleInfos = _ruleInfos,
            ResultTarget = _resultTarget,
            ResultLabel = _resultLabel,
            Reasons = Reasons,
            CleanPushLine = CleanPushLine,
            BannerText = BannerText,
            BannerOffersSettingsFile = BannerOffersSettingsFile
        };
    }

    /// <summary>
    /// What was kept for a kind of review that is not on the page, or the page before its first review.
    /// </summary>
    private ReviewState KeptOrBlank(ReviewKind kind)
    {
        var kept = _states.Of(kind);

        return kept == null ? ReviewStates.Blank(kind) : kept;
    }

    /// <summary>
    /// What a kind of review shows now, on the page or kept, with what was folded and filtered while a run was under way.
    /// </summary>
    private ReviewState StateOf(ReviewKind kind)
    {
        return kind == ChosenKind ? Capture() : KeptOrBlank(kind);
    }

    /// <summary>
    /// Puts a state on the page. What the buttons and the prompt read is set before the values that announce themselves, so that
    /// each announcement finds all of it in place.
    /// </summary>
    private void ShowState(ReviewState state)
    {
        _result = state.Result;
        _ruleInfos = state.RuleInfos;
        _resultTarget = state.ResultTarget;
        _resultLabel = state.ResultLabel;
        RuleCount.ChosenRule = state.ChosenRule;
        RuleCount.Rows = state.RuleRows;
        RuleCount.Head = state.RulesHead;
        RuleCount.ShowAllText = state.ShowAllText;
        FileGroups = state.FileGroups;
        Panel = state.Panel;
        FilesLine = state.FilesLine;
        Reasons = state.Reasons;
        CleanPushLine = state.CleanPushLine;
        Verdict = state.Verdict;
        HasResult = state.HasResult;
        BannerOffersSettingsFile = state.BannerOffersSettingsFile;
        BannerText = state.BannerText;
        OnPropertyChanged(nameof(CanCopyAll));
        RuleCount.RefreshShown();
        RefreshRerunPause();
        NotifyRunButton();
    }

    /// <summary>
    /// A rerun of the unstaged changes while their result is on the page keeps that result in view, but pauses what would hand it over
    /// or change the files it read: Copy all, each finding's copy button and each fix.
    /// </summary>
    private void HoldForRerun(ReviewKind kind, ReviewState prior)
    {
        _rerun.Hold(kind, prior, _rows.ReviewTimeOf(kind));
        PreviousUnstagedResultCue = _rerun.Cue;
        PreviousUnstagedResultText = _rerun.Text;
        RefreshRerunPause();
    }

    /// <summary>
    /// Ends the hold when the run comes back, before its outcome is shown; the strip goes before its words do.
    /// </summary>
    private void ReleaseAfterRerun()
    {
        _rerun.Release();
        RefreshRerunPause();
        PreviousUnstagedResultText = _rerun.Text;
        PreviousUnstagedResultCue = _rerun.Cue;
    }

    /// <summary>
    /// Copy all and the strip follow the result on the page: paused while it is the held one, as usual for any other, so that moving
    /// the choice during the rerun leaves the other kinds' results as they were.
    /// </summary>
    private void RefreshRerunPause()
    {
        var paused = _rerun.IsHeld(_result);

        CopyAll.IsAvailable = !paused;
        ShowsPreviousUnstagedResult = paused;
    }

    /// <summary>
    /// Sets what the block before a review says about the rules: nothing while they are not read.
    /// </summary>
    public void ShowRulesLine(RulesOn counts)
    {
        RulesLine = new RulesLineViewModel(counts);
    }

    private ReviewKind KindOf(ReviewChoiceViewModel choice)
    {
        if(ReferenceEquals(choice, Choices[3]))
            return ReviewKind.Unstaged;

        if(ReferenceEquals(choice, Choices[2]))
            return ReviewKind.Folder;

        return ReferenceEquals(choice, Choices[1]) ? ReviewKind.Staged : ReviewKind.Push;
    }

    /// <summary>
    /// Shows what a run came back with, for the kind it was started for. A run that could not review, or came back with nothing,
    /// leaves its kind with the verdict it had before the run, or with the one of the rule chosen or cleared meanwhile.
    /// </summary>
    private void ShowOutcome(ReviewKind kind, ReviewRunOutcome ran, ReviewState prior, string target)
    {
        if(ran != null && ran.Problem != null)
        {
            ShowOrKeep(kind, ReviewResultPresenter.Refused(StateOf(kind), prior, ran.Problem, true));
            return;
        }

        if(ran != null && ran.Result != null)
        {
            ShowResult(ran, target);
            return;
        }

        if(ran != null && ran.Scope != null)
        {
            BlockingCount = 0;
            ShowOrKeep(kind, ReviewResultPresenter.NoPush(ran.Scope));
            return;
        }

        ShowOrKeep(kind, ReviewResultPresenter.Restore(StateOf(kind), prior));
    }

    /// <summary>
    /// Shows the result of a run, with what the screen keeps of it whichever kind is chosen by now: the count on the rail, of the push
    /// and the staged changes alone, the index the staged changes were read from, and the folder among the last ones reviewed.
    /// </summary>
    private void ShowResult(ReviewRunOutcome ran, string target)
    {
        var state = _presenter.Present(ran, target, Picker.LabelOf(target), RuleCount);

        if(ran.Kind == ReviewKind.Staged)
        {
            _lookup.RememberStaged(ran.Result);
            StagedChanged = false;
        }

        if(ran.Kind == ReviewKind.Push || ran.Kind == ReviewKind.Staged)
            BlockingCount = ReviewFindings.BlockingCount(ran.Result.Findings);

        if(ran.Kind == ReviewKind.Folder && target.Length > 0)
            Picker.Remember(target);

        ShowOrKeep(ran.Kind, state);
    }

    /// <summary>
    /// The page shows the state of a run when its kind is still chosen. When another kind is chosen by now, the state, its banner
    /// included, is kept for its own kind and the page stays as it is.
    /// </summary>
    private void ShowOrKeep(ReviewKind kind, ReviewState state)
    {
        if(kind == ChosenKind)
        {
            ShowState(state);
        }
        else
        {
            _states.Save(kind, state);
        }
    }

    private void OnGroupOpenChanged(object sender, PropertyChangedEventArgs args)
    {
        if(string.CompareOrdinal(args.PropertyName, nameof(FileGroupViewModel.IsOpen)) != 0)
            return;

        UpdateOpenAllText();
        if(!_itemsPaused)
            _items.Sync(FileGroups);
    }

    private ITextClipboard CurrentClipboard()
    {
        return Clipboard;
    }

    /// <summary>
    /// The prompt for the review as shown.
    /// </summary>
    private ReviewPrompt PromptOfShown()
    {
        return new ReviewPrompt(_result, _ruleInfos, RuleCount.ChosenRule);
    }

    private string BuildAllPrompt()
    {
        return PromptOfShown().Build();
    }

    private void ShowFile(FileGroupViewModel group)
    {
        group.IsOpen = true;
        var requested = FileRevealRequested;

        if(requested != null)
            requested(group);
    }

    /// <summary>
    /// The screen follows the folding of the files on the page and of no others, whichever way they came there: from a run that just
    /// ended or from the kept state of their kind.
    /// </summary>
    partial void OnFileGroupsChanged(IReadOnlyList<FileGroupViewModel> oldValue, IReadOnlyList<FileGroupViewModel> newValue)
    {
        foreach(var group in oldValue)
        {
            group.PropertyChanged -= OnGroupOpenChanged;
        }

        foreach(var group in newValue)
        {
            group.PropertyChanged += OnGroupOpenChanged;
        }

        UpdateOpenAllText();
        _items.Sync(newValue);
    }

    /// <summary>
    /// Makes the list the page shows match the files: the rows that stay are kept (and so are their controls), the others come and go.
    /// </summary>
    public void SyncItems()
    {
        _items.Sync(FileGroups);
    }

    private void UpdateOpenAllText()
    {
        OpenAllText = ReviewResultPresenter.OpenAllTextOf(FileGroups);
    }
}