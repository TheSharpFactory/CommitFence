using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using CF.App.Shell;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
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
    private static string CleanLine { get; } = "No findings in the reviewed changes. Every file is in the Files panel.";
    private static string HeldResultRest { get; } = " until this one finishes. Copying and fixes are paused.";

    private readonly ReviewItemList _items;
    private readonly ReviewVerdicts _verdicts;
    private readonly ReviewExecution _execution;
    private bool _itemsPaused;

    private readonly OpenedFolder _folder;
    private readonly ErrorReport _errors;
    private readonly ReviewLookup _lookup;
    private readonly ReviewFindingRows _rows;
    private readonly ReviewStates _states = new ReviewStates();
    private ReviewResult _result;
    private Dictionary<Finding, RuleInfo> _ruleInfos = new Dictionary<Finding, RuleInfo>();
    private string _resultTarget = string.Empty;
    private string _resultLabel = string.Empty;
    private ReviewResult _heldResult;
    private IReadOnlyList<FileGroupViewModel> _heldGroups = new List<FileGroupViewModel>();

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
        _verdicts = new ReviewVerdicts(parts.Clock);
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
    /// The rule chosen in the count by rule; null when all findings are shown.
    /// </summary>
    private string ChosenRule
    {
        get
        {
            return RuleCount.ChosenRule;
        }
    }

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

    /// <summary>Whether one of the saved review results contains this judgment.</summary>
    public bool HoldsStructureJudgment(StructureJudgment judgment)
    {
        return !IsBusy && (ReviewStates.Matches(_result, judgment) || _states.Holds(judgment));
    }

    public bool ShowStructureJudgment(StructureJudgment judgment)
    {
        if(!HoldsStructureJudgment(judgment))
            return false;

        if(!ReviewStates.Matches(_result, judgment))
            SelectedChoice = ChoiceOf(_states.KindHolding(judgment));

        return true;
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

        Restore(_states.Of(kind), kind);
        NotifyRunButton();
        RuleCount.RefreshShown();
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

    partial void OnHasResultChanged(bool value)
    {
        NotifyRunButton();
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
        var before = Verdict;
        var kind = KindOf(SelectedChoice);
        var target = FolderPath;

        BannerText = null;
        Picker.IsOpen = false;
        HoldUnstagedResult(kind);
        Verdict = kind == ReviewKind.Unstaged ? ReviewVerdicts.UnstagedRunning() : VerdictViewModel.Running();
        try
        {
            var ran = await _execution.ExecuteAsync(kind, target);

            ReleaseUnstagedResult();
            ShowOutcome(kind, ran, before, target);
        }
        catch(Exception exception)
        {
            ReleaseUnstagedResult();
            ShowFailure(kind, before, _errors.Record(exception, "The review failed unexpectedly."));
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
        ApplyRule();
        RefreshPanelFiles();
        OnPropertyChanged(nameof(CanCopyAll));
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
            OpenAllText = OpenAllText,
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

    private void Restore(ReviewState state, ReviewKind kind)
    {
        if(state == null)
        {
            Blank(kind);
            return;
        }

        ShowState(state);
    }

    private void Blank(ReviewKind kind)
    {
        ShowState(ReviewStates.Blank(kind));
        if(kind == ReviewKind.Unstaged)
            Verdict = ReviewVerdicts.UnstagedBefore();
    }

    private void ShowState(ReviewState state)
    {
        Verdict = state.Verdict;
        HasResult = state.HasResult;
        FileGroups = state.FileGroups;
        Panel = state.Panel;
        FilesLine = state.FilesLine;
        OpenAllText = state.OpenAllText;
        RuleCount.Rows = state.RuleRows;
        RuleCount.Head = state.RulesHead;
        RuleCount.ChosenRule = state.ChosenRule;
        RuleCount.ShowAllText = state.ShowAllText;
        _result = state.Result;
        _ruleInfos = state.RuleInfos;
        _resultTarget = state.ResultTarget;
        _resultLabel = state.ResultLabel;
        Reasons = state.Reasons;
        CleanPushLine = state.CleanPushLine;
        BannerOffersSettingsFile = state.BannerOffersSettingsFile;
        BannerText = state.BannerText;
        OnPropertyChanged(nameof(CanCopyAll));
        RefreshRerunPause();
    }

    /// <summary>
    /// A rerun of the unstaged changes while their result is on the page keeps that result in view, but pauses what would hand it over
    /// or change the files it read: Copy all, each finding's copy button and each fix. The time of the strip is the time that result
    /// was reviewed. A first run, or a run of another kind, holds nothing.
    /// </summary>
    private void HoldUnstagedResult(ReviewKind kind)
    {
        if(kind != ReviewKind.Unstaged || !HasResult || _result == null)
            return;

        _heldResult = _result;
        _heldGroups = FileGroups;
        var cue = HeldResultCue(_rows.ReviewTimeOf(ReviewKind.Unstaged));

        PreviousUnstagedResultCue = cue;
        PreviousUnstagedResultText = cue + HeldResultRest;
        PauseFindings(_heldGroups, true);
        RefreshRerunPause();
    }

    /// <summary>
    /// Ends the hold when the rerun comes back, before its outcome is shown: the held findings and Copy all answer by their usual rules
    /// again, whether the outcome replaces them or the run failed and they stay. Nothing happens when nothing is held.
    /// </summary>
    private void ReleaseUnstagedResult()
    {
        if(_heldResult == null)
            return;

        PauseFindings(_heldGroups, false);
        _heldResult = null;
        _heldGroups = new List<FileGroupViewModel>();
        RefreshRerunPause();
        PreviousUnstagedResultText = string.Empty;
        PreviousUnstagedResultCue = string.Empty;
    }

    /// <summary>
    /// Copy all and the strip follow the result on the page: paused while it is the held one, as usual for any other, so that moving
    /// the choice during the rerun leaves the other kinds' results as they were.
    /// </summary>
    private void RefreshRerunPause()
    {
        var paused = _heldResult != null && ReferenceEquals(_result, _heldResult);

        CopyAll.IsAvailable = !paused;
        ShowsPreviousUnstagedResult = paused;
    }

    private static void PauseFindings(IReadOnlyList<FileGroupViewModel> groups, bool paused)
    {
        foreach(var group in groups)
        {
            foreach(var finding in group.Findings)
            {
                finding.IsPausedForRerun = paused;
            }
        }
    }

    /// <summary>
    /// The start of the strip's words, which is also the cue in the bar. Without a known time they name no time rather than make one
    /// up.
    /// </summary>
    private static string HeldResultCue(string reviewedAt)
    {
        if(string.IsNullOrEmpty(reviewedAt))
            return "Showing the earlier review";

        return $"Showing the review from {reviewedAt}";
    }

    /// <summary>
    /// Sets what the block before a review says about the rules: nothing while they are not read.
    /// </summary>
    public void ShowRulesLine(RulesOn counts)
    {
        RulesLine = new RulesLineViewModel(counts);
    }

    private ReviewChoiceViewModel ChoiceOf(ReviewKind kind)
    {
        switch(kind)
        {
            case ReviewKind.Staged:
                return Choices[1];
            case ReviewKind.Folder:
                return Choices[2];
            case ReviewKind.Unstaged:
                return Choices[3];
            default:
                return Choices[0];
        }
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
    /// Shows what a run came back with, for the kind it was started for. When that kind is still chosen the page shows it; when
    /// another kind is chosen by now, the outcome, its banner included, goes to the kept state of its own kind and the page stays as it
    /// is. A run that failed (no outcome) leaves its kind as it was before the run.
    /// </summary>
    private void ShowOutcome(ReviewKind kind, ReviewRunOutcome ran, VerdictViewModel before, string target)
    {
        var shown = EnterPageOf(kind);

        ShowOnPage(ran, before, target);
        LeavePageOf(kind, shown);
    }

    /// <summary>
    /// A run that failed in a way nobody expected: its kind keeps the state it had before the run, with the banner that says so. The
    /// banner shows now only when that kind is still chosen; otherwise it waits in that kind's kept state.
    /// </summary>
    private void ShowFailure(ReviewKind kind, VerdictViewModel before, string report)
    {
        var shown = EnterPageOf(kind);

        Verdict = before;
        BannerText = report;
        BannerOffersSettingsFile = false;
        LeavePageOf(kind, shown);
    }

    /// <summary>
    /// Puts the kept state of a kind on the page, so that a run's outcome can be shown on it, when that kind is not the one chosen.
    /// Returns what the page showed, to put back; null when the kind is the one chosen and nothing was moved.
    /// </summary>
    private ReviewState EnterPageOf(ReviewKind kind)
    {
        if(kind == ChosenKind)
            return null;

        var shown = Capture();
        var kept = _states.Of(kind);

        if(kept == null)
        {
            Blank(kind);
        }
        else
        {
            ShowState(kept);
        }

        return shown;
    }

    /// <summary>
    /// Keeps the page as the state of a kind that is not chosen, and puts back what the page showed before.
    /// </summary>
    private void LeavePageOf(ReviewKind kind, ReviewState shown)
    {
        if(shown == null)
            return;

        _states.Save(kind, Capture());
        ShowState(shown);
    }

    private void ShowOnPage(ReviewRunOutcome ran, VerdictViewModel before, string target)
    {
        if(ran == null)
        {
            Verdict = before;
            return;
        }

        Show(ran, before, target);
    }

    private void Show(ReviewRunOutcome ran, VerdictViewModel before, string target)
    {
        if(ran.Problem != null)
        {
            BannerText = ran.Problem;
            BannerOffersSettingsFile = true;
            Verdict = before;
            return;
        }

        if(ran.Result == null)
        {
            if(ran.Scope == null)
            {
                Verdict = before;
                return;
            }

            // no push this time: the result of an earlier run is gone, as on a first run
            Blank(ReviewKind.Push);
            BlockingCount = 0;
            Verdict = ReviewVerdicts.NoPush(ran.Scope);
            return;
        }

        switch(ran.Kind)
        {
            case ReviewKind.Staged:
                ShowStagedResult(ran.Result, ran.Rules, ran.Staged);
                break;
            case ReviewKind.Folder:
                ShowFolderResult(ran.Result, ran.Rules, target);
                break;
            case ReviewKind.Unstaged:
                ShowUnstagedResult(ran.Result, ran.Rules);
                break;
            default:
                ShowResult(ran.Result, ran.Rules, ran.Scope);
                break;
        }
    }

    private void ShowResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, PushScopeAnswer scope)
    {
        _result = result;
        _ruleInfos = rules;
        var refs = scope.Scope == null ? null : scope.Scope.PushedRefs.Refs;
        var commit = refs != null && refs.Count > 0 ? refs[0].LocalObject : string.Empty;

        _rows.RememberCommit(ReviewKind.Push, commit);
        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = rules, Kind = ReviewKind.Push });

        SetFiles(groups);
        BuildFileLists(result, groups, ReviewKind.Push);
        Reasons = ReviewReasonsViewModel.Of(result, OpenDoctorFromReview);
        FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        Verdict = _verdicts.Describe(result, ReviewFileRows.FilesOf(groups));
        BlockingCount = ReviewFindings.BlockingCount(result.Findings);
        HasResult = true;
        UpdateOpenAllText();
    }

    private void ShowStagedResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, StagedAnswer staged)
    {
        _result = result;
        _ruleInfos = rules;
        _lookup.RememberStaged(result);
        _rows.RememberCommit(ReviewKind.Staged, result.CommitReviewed);
        StagedChanged = false;
        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = rules, Kind = ReviewKind.Staged });

        SetFiles(groups);
        BuildFileLists(result, groups, ReviewKind.Staged);
        Reasons = ReviewReasonsViewModel.Of(result, OpenDoctorFromReview);
        FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        Verdict = _verdicts.DescribeStaged(result, ReviewFileRows.FilesOf(groups), staged, _rows.CommitOf(ReviewKind.Staged));
        BlockingCount = ReviewFindings.BlockingCount(result.Findings);
        HasResult = true;
        UpdateOpenAllText();
        NotifyRunButton();
    }

    /// <summary>
    /// The result of a review of the unstaged changes. The time it is shown is taken once: the code of its findings and its time fact
    /// name the same minute. The rail's count stays the push's.
    /// </summary>
    private void ShowUnstagedResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules)
    {
        _result = result;
        _ruleInfos = rules;
        var reviewedAt = _verdicts.ReviewedNow();

        _rows.RememberReviewTime(ReviewKind.Unstaged, reviewedAt);
        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = rules, Kind = ReviewKind.Unstaged });

        SetFiles(groups);
        BuildFileLists(result, groups, ReviewKind.Unstaged);
        Reasons = UnstagedReasons(result);
        FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        Verdict = ReviewVerdicts.DescribeUnstaged(result, reviewedAt);
        HasResult = true;
        UpdateOpenAllText();
        NotifyRunButton();
    }

    /// <summary>
    /// What the unstaged review could not check, in every outcome. A blocking finding keeps the blocking verdict even when files
    /// could not be checked, and the list still names those files.
    /// </summary>
    private ReviewReasonsViewModel UnstagedReasons(ReviewResult result)
    {
        return ReviewReasonsViewModel.OfUnstaged(result, OpenDoctorFromReview);
    }

    private void ShowFolderResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, string target)
    {
        _result = result;
        _ruleInfos = rules;
        _rows.RememberCommit(ReviewKind.Folder, result.CommitReviewed);
        _resultTarget = target;
        _resultLabel = Picker.LabelOf(target);
        if(target.Length > 0)
            Picker.Remember(target);

        RuleCount.ChosenRule = null;
        RuleCount.Build(result, rules);
        Reasons = ReviewReasonsViewModel.Of(result, OpenDoctorFromReview);
        ApplyRule();
        BuildFileLists(result, FileGroups, ReviewKind.Folder);
        HasResult = true;
        NotifyRunButton();
    }

    private void SetFiles(List<FileGroupViewModel> groups)
    {
        foreach(var group in groups)
        {
            group.PropertyChanged += OnGroupOpenChanged;
        }

        FileGroups = groups;
        UpdateOpenAllText();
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
        return new ReviewPrompt(_result, _ruleInfos, ChosenRule);
    }

    private string BuildAllPrompt()
    {
        return PromptOfShown().Build();
    }

    private void BuildFileLists(ReviewResult result, IReadOnlyList<FileGroupViewModel> groups, ReviewKind kind)
    {
        var rows = new ReviewPanelRows(result, groups, ShowFile);

        CleanPushLine = rows.AllClean ? CleanLine : string.Empty;
        Panel = rows.Build(kind, ChosenRule);
    }

    /// <summary>
    /// Puts the panel of a folder review in step with the rule chosen: every file stays listed, here or in the main list.
    /// </summary>
    private void RefreshPanelFiles()
    {
        if(_result == null)
            return;

        Panel = new ReviewPanelRows(_result, FileGroups, ShowFile).Refresh(Panel.Clean, ChosenRule);
    }

    /// <summary>
    /// Shows the folder result again for the rule chosen, or for all: the files and their tallies, the line above them, the
    /// heading and its counts, the head of the count by rule and the rows that step back.
    /// </summary>
    private void ApplyRule()
    {
        if(_result == null)
            return;

        RuleCount.Mark(_result.Findings.Count);

        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = _result, Rules = _ruleInfos, OnlyRule = ChosenRule, Kind = ReviewKind.Folder });

        SetFiles(groups);
        if(ChosenRule == null)
        {
            FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        }
        else
        {
            FilesLine = $"{ReviewFileRows.FilesOf(groups)} {(ReviewFileRows.FilesOf(groups) == 1 ? "file" : "files")} with findings of {ChosenRule}, most findings first";
        }

        Verdict = _verdicts.DescribeFolder(new FolderVerdictRequest
        {
            Result = _result,
            FilesShown = ReviewFileRows.FilesOf(groups),
            ChosenRule = ChosenRule,
            Label = _resultLabel,
            ClearRule = RuleCount.ClearCommand
        });
    }

    private void ShowFile(FileGroupViewModel group)
    {
        group.IsOpen = true;
        var requested = FileRevealRequested;

        if(requested != null)
            requested(group);
    }

    partial void OnFileGroupsChanged(IReadOnlyList<FileGroupViewModel> value)
    {
        _items.Sync(FileGroups);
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
        OpenAllText = ReviewFindingRows.HasOpenGroup(FileGroups) ? "Fold all" : "Open all";
    }
}