using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using CF.App.Shell;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Prompts;
using CF.Core.Review;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The Review screen: the bar with its choice and run button, the verdict, the panel (the files of a push, or the count by rule
/// of a folder) and the files with their findings. It holds no logic of the product: the body finds the scope of the push or of
/// the folder and reviews it, this shows the answer. The review runs off the window's thread; the window stays usable and a second
/// press starts nothing. Each kind of review keeps its last result while the program runs; moving the choice starts nothing.
/// </summary>
internal sealed partial class ReviewViewModel : ObservableObject
{
    private static int StartOpenUpTo { get; } = 20;
    private static string CleanLine { get; } = "No findings in the reviewed changes. Every file is in the Files panel.";
    private const int _shortCommit = 7;

    private readonly ReviewItemList _items;
    private readonly ReviewVerdicts _verdicts;
    private readonly ReviewExecution _execution;
    private bool _itemsPaused;

    private readonly IReviewService _review;
    private readonly ReviewFixQueue _fixes;
    private readonly ConditionalWeakTable<ReviewResult, ReviewFixSession> _fixSessions = new ConditionalWeakTable<ReviewResult, ReviewFixSession>();
    private readonly IClock _clock;
    private readonly OpenedFolder _folder;
    private readonly Action<string> _showRule;
    private readonly ReviewStates _states = new ReviewStates();
    private string _stagedTreeAtRun = string.Empty;
    private string _stagedBaseAtRun = string.Empty;
    private string _stagedCommit = string.Empty;
    private string _folderCommit = string.Empty;
    private string _pushCommit = string.Empty;
    private ReviewResult _result;
    private Dictionary<Finding, RuleInfo> _ruleInfos = new Dictionary<Finding, RuleInfo>();
    private string _resultTarget = string.Empty;
    private string _resultLabel = string.Empty;
    private bool _startsOpen;
    private bool _running;
    private bool _busyInEmptyBlock;
    private int _generation;

    private bool BusyRunIsMain { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsEmptyBlock), nameof(ShowsResultEmpty), nameof(ShowsHeroEmpty), nameof(ShowsRulesLine), nameof(ShowsReadyRules), nameof(ShowsBarRun), nameof(ShowsBlockRun), nameof(RunIsMain), nameof(RunIsSecond), nameof(CanCopyAll))]
    [NotifyCanExecuteChangedFor(nameof(RunFromButtonCommand), nameof(RunCommand))]
    public partial VerdictViewModel Verdict { get; set; }

    /// <summary>
    /// The staged files are not the ones the review of the staged changes read: the run button says "Review now" and a line says so.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResultMatches), nameof(RunText), nameof(RunName), nameof(RunIsMain), nameof(RunIsSecond), nameof(RunShowsIcon), nameof(ShowsStagedChanged))]
    public partial bool StagedChanged { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RunText), nameof(RunName), nameof(CanRun), nameof(RunShowsIcon), nameof(RunIsMain), nameof(RunIsSecond), nameof(ShowsEmptyBlock), nameof(ShowsResultEmpty), nameof(ShowsHeroEmpty), nameof(ShowsBarRun), nameof(ShowsBlockRun))]
    [NotifyCanExecuteChangedFor(nameof(RunFromButtonCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCopyAll))]
    public partial bool HasResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBanner), nameof(ShowsEmptyBlock), nameof(ShowsResultEmpty), nameof(ShowsHeroEmpty), nameof(ShowsRulesLine), nameof(ShowsBarRun))]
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
    [NotifyPropertyChangedFor(nameof(ShowsRulesLine), nameof(ShowsReadyRules))]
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
    [NotifyPropertyChangedFor(nameof(PanelIsListed), nameof(PanelToggleText), nameof(PanelToggleName))]
    public partial bool IsOnePane { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelIsListed), nameof(PanelToggleText), nameof(PanelToggleName))]
    public partial bool PanelShown { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFolderChosen), nameof(HasRulePanel), nameof(PanelToggleName), nameof(RunText), nameof(RunName), nameof(RunIsMain), nameof(RunIsSecond), nameof(RunShowsIcon))]
    public partial ReviewChoiceViewModel SelectedChoice { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRulePanel))]
    public partial IReadOnlyList<RuleRowViewModel> RuleRows { get; set; } = new List<RuleRowViewModel>();

    [ObservableProperty]
    public partial string RulesHead { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChosenRule), nameof(CanCopyAll))]
    public partial string ChosenRule { get; set; }

    [ObservableProperty]
    public partial string ShowAllText { get; set; } = string.Empty;

    public ReviewViewModel(IReviewService review, IClock clock, OpenedFolder folder, Action<string> showRule, IFixService fixes = null)
    {
        Picker = new FolderPickerViewModel(folder);
        _review = review;
        _fixes = fixes == null ? null : new ReviewFixQueue(fixes);
        _clock = clock;
        _folder = folder;
        _showRule = showRule;
        CopyAll = new CopyButtonViewModel("Copy all as a prompt", BuildAllPrompt, () => Clipboard);
        _items = new ReviewItemList(new ReviewHeadViewModel(this), new ReviewTailViewModel(this));
        _verdicts = new ReviewVerdicts(clock);
        _execution = new ReviewExecution(review, folder);
        Choices = new List<ReviewChoiceViewModel>
        {
            new ReviewChoiceViewModel("The push", "branch", true),
            new ReviewChoiceViewModel("Staged changes", "staged", true),
            new ReviewChoiceViewModel("A folder", "folder", true)
        };
        SelectedChoice = Choices[0];
        Verdict = folder.InsideRepository ? ReviewVerdicts.Starting() : VerdictViewModel.Blank(VerdictKind.NoRepository, "No repository open", "Open a folder inside a git repository to review what a push would send.");
    }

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

    private void OpenConfigLine(int line)
    {
        var folder = Path.GetDirectoryName(_folder.SettingsPath) ?? string.Empty;

        OpenLineRequested?.Invoke(Path.Combine(folder, ".editorconfig"), line);
    }

    /// <summary>
    /// Raised when the picker asks for the system's own dialog: true for a folder, false for a project file. The view answers with
    /// <see cref="UseTarget" />.
    /// </summary>
    public event Action<bool> ChooseRequested;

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
            return HasResult && _result != null && (FindingsShown().Count > 0 || _result.Outcome == ReviewOutcome.Incomplete
                || _result.Coverage.Any(entry => entry.Status != CoverageStatus.Reviewed));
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
    /// The editor that opens a file at a line, when the window found one: the words of the button on a finding's code.
    /// </summary>
    public string EditorName { get; set; }

    public bool ShowsStagedChanged
    {
        get { return IsStagedChosen && StagedChanged && HasResult; }
    }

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

    public string RunText
    {
        get
        {
            if(IsBusy)
                return "Reviewing";

            return ResultMatches ? "Review again" : "Review now";
        }
    }

    public string RunName { get { return IsBusy ? "Reviewing, busy" : RunText; } }

    /// <summary>
    /// "Review now" keeps its shield; "Review again", the second button, has its words alone.
    /// </summary>
    public bool RunShowsIcon
    {
        get
        {
            return !IsBusy && !ResultMatches;
        }
    }

    /// <summary>
    /// The main look: no result for the choice, and an incomplete review (which is no result either).
    /// </summary>
    public bool RunIsMain
    {
        get
        {
            return IsBusy ? BusyRunIsMain : !ResultMatches || Verdict.IsIncomplete;
        }
    }

    public bool RunIsSecond
    {
        get
        {
            return !RunIsMain;
        }
    }

    /// <summary>
    /// States before a review take the sheet: one block in the middle of the pane, in place of the verdict.
    /// </summary>
    public bool ShowsEmptyBlock
    {
        get
        {
            return (IsBusy && _busyInEmptyBlock)
                || (Verdict.Kind is VerdictKind.NoReview or VerdictKind.NoPush or VerdictKind.NoRepository or VerdictKind.StagedReady or VerdictKind.StagedUnreadable or VerdictKind.NothingStaged && !HasBanner);
        }
    }

    /// <summary>
    /// The block before a review holds the run button itself, so the review bar does not draw its own then.
    /// </summary>
    public bool ShowsBarRun
    {
        get
        {
            return !(IsBusy && _busyInEmptyBlock)
                && !(ShowsEmptyBlock && Verdict.Kind is VerdictKind.NoReview or VerdictKind.StagedReady or VerdictKind.NothingStaged)
                && !Verdict.ShowsTryAgain;
        }
    }

    public bool ShowsBlockRun { get { return Verdict.HasButton || (IsBusy && _busyInEmptyBlock); } }

    public bool HasCleanPush
    {
        get
        {
            return CleanPushLine.Length > 0;
        }
    }

    /// <summary>
    /// The rules line stands in the block before a review, once the rules are read.
    /// </summary>
    public bool ShowsRulesLine
    {
        get
        {
            return ShowsEmptyBlock && Verdict.Kind is VerdictKind.NoReview && RulesLine.IsKnown;
        }
    }

    /// <summary>
    /// The rules line of the head of a staged result before a review, neutral: how many rules are on and how they act on a push.
    /// </summary>
    public bool ShowsReadyRules
    {
        get { return Verdict.Kind == VerdictKind.StagedReady && RulesLine.IsKnown; }
    }

    /// <summary>
    /// A state before a review of the staged changes takes the head of a result in the main column; the others take the block in the middle.
    /// </summary>
    public bool ShowsResultEmpty
    {
        get { return ShowsEmptyBlock && Verdict.ShowsResultHead; }
    }

    public bool ShowsHeroEmpty
    {
        get { return ShowsEmptyBlock && !Verdict.ShowsResultHead; }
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

    /// <summary>
    /// The panel of a folder: the count by rule.
    /// </summary>
    public bool HasRulePanel
    {
        get
        {
            return IsFolderChosen && RuleRows.Count > 0;
        }
    }

    public bool HasChosenRule
    {
        get
        {
            return ChosenRule != null;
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
    /// Whether the panel's rows are listed: always in two panes, and in one pane once "Show" is pressed.
    /// </summary>
    public bool PanelIsListed
    {
        get
        {
            return !IsOnePane || PanelShown;
        }
    }

    public string PanelToggleName
    {
        get { return $"{PanelToggleText} the files of {CleanFilesViewModel.ScopeName(KindOf(SelectedChoice), "this push")}"; }
    }

    public string PanelToggleText
    {
        get
        {
            return PanelShown ? "Hide" : "Show";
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
    /// Takes the keyboard's Escape: it closes the picker, or else ends a rule chosen. Returns whether it did anything.
    /// </summary>
    public bool EscapePressed()
    {
        if(Picker.IsOpen)
        {
            Picker.IsOpen = false;
            return true;
        }

        if(ChosenRule == null)
            return false;

        ClearRule();
        return true;
    }

    /// <summary>
    /// Looks for the push again while nothing is reviewed: a branch without a remote says so, and a branch with one says that
    /// no review has been made yet.
    /// </summary>
    public async Task RefreshAsync()
    {
        CheckNote = string.Empty;
        await LookAgainAsync();
    }

    /// <summary>
    /// Does what RefreshAsync says and answers what kind of verdict this lookup put on the screen, or nothing when it put none (it
    /// was superseded by another lookup, or there was nothing to change).
    /// </summary>
    private async Task<VerdictKind?> LookAgainAsync()
    {
        if(_running || IsFolderChosen || !_folder.InsideRepository)
            return null;

        if(IsStagedChosen)
            return await RefreshStagedAsync();

        if(HasResult)
            return null;

        var generation = ++_generation;
        var answer = await Task.Run(() => _review.FindPushScope(_folder.FolderPath));

        if(generation != _generation || _running || IsFolderChosen || HasResult)
            return null;

        Verdict = answer.HasPush ? ReviewVerdicts.Starting() : ReviewVerdicts.NoPush(answer);
        return Verdict.Kind;
    }

    /// <summary>
    /// Looks at the index while the staged changes are chosen: before a review it says how many files are staged, or that nothing is;
    /// after one it notices that the staged files are not the ones the review read.
    /// </summary>
    private async Task<VerdictKind?> RefreshStagedAsync()
    {
        var generation = ++_generation;
        var answer = await Task.Run(() => _review.FindStaged(_folder.FolderPath));

        if(generation != _generation || _running || !IsStagedChosen)
            return null;

        if(HasResult)
        {
            StagedChanged = answer.Reason.Length == 0 && (answer.IndexTree != _stagedTreeAtRun || answer.BaseTree != _stagedBaseAtRun);
            return null;
        }

        Verdict = ReviewVerdicts.StagedBlank(answer);
        return Verdict.Kind;
    }

    /// <summary>
    /// What "Check again" found when the index is still empty: said once to a screen reader, and shown beside the button. Empty at
    /// every other time: any ordinary refresh and any change of scope clears it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCheckNote))]
    public partial string CheckNote { get; set; } = string.Empty;

    public bool HasCheckNote
    {
        get { return CheckNote.Length > 0; }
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
    private async Task CheckAgainAsync()
    {
        var before = Verdict.Kind;

        CheckNote = string.Empty;
        IsChecking = true;
        VerdictKind? applied;

        try
        {
            applied = await LookAgainAsync();
            if(applied == VerdictKind.NothingStaged)
                CheckNote = $"Still nothing staged, {_clock.Now.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)}.";
        }
        finally
        {
            IsChecking = false;
        }

        // only the check whose answer is on the screen moves the keyboard; one that was superseded or changed nothing leaves it where it is,
        // and the answer that changes nothing is announced where it stands
        if(applied.HasValue && (before != VerdictKind.NothingStaged || applied != VerdictKind.NothingStaged))
            CheckedAgain?.Invoke(applied.Value);
    }

    /// <summary>
    /// Whether the index is being read again, from "Check again" or "Try again": the button keeps its place and says so.
    /// </summary>
    [ObservableProperty]
    public partial bool IsChecking { get; private set; }

    /// <summary>
    /// "Open Doctor", beside "Try again" when the index could not be read.
    /// </summary>
    [RelayCommand]
    private void OpenDoctorFromReview()
    {
        OpenDoctorRequested?.Invoke();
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
        Picker.IsOpen = false;
        CheckNote = string.Empty;
        var kind = KindOf(newValue);

        Restore(_states.Of(kind), kind);
        NotifyRunButton();
        OnPropertyChanged(nameof(ShowsStagedChanged));
        if(kind != ReviewKind.Folder)
            _ = RefreshAsync();
    }

    partial void OnHasResultChanged(bool value)
    {
        NotifyRunButton();
    }

    private void NotifyRunButton()
    {
        OnPropertyChanged(nameof(ResultMatches));
        OnPropertyChanged(nameof(RunText));
        OnPropertyChanged(nameof(RunName));
        OnPropertyChanged(nameof(RunIsMain));
        OnPropertyChanged(nameof(RunIsSecond));
        OnPropertyChanged(nameof(RunShowsIcon));
    }

    private bool CanUseRunButton()
    {
        return IsBusy || CanRun;
    }

    [RelayCommand(CanExecute = nameof(CanUseRunButton))]
    private void RunFromButton()
    {
        if(CanRun)
            RunCommand.Execute(null);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        if(_running || !CanRun)
            return;

        _busyInEmptyBlock = ShowsEmptyBlock && Verdict.HasButton;
        BusyRunIsMain = _busyInEmptyBlock || RunIsMain;
        _running = true;
        AppliedFixes.Reset();
        _generation++;
        IsBusy = true;
        RunCommand.NotifyCanExecuteChanged();
        var before = Verdict;
        var kind = KindOf(SelectedChoice);
        var target = FolderPath;

        BannerText = null;
        Picker.IsOpen = false;
        Verdict = VerdictViewModel.Running();
        try
        {
            var ran = await Task.Run(() => _execution.Execute(kind, target));

            Show(ran, before, target);
        }
        catch(Exception exception)
        {
            BannerText = UnexpectedErrors.Report.Record(exception, "The review failed unexpectedly.");
            BannerOffersSettingsFile = false;
            Verdict = before;
        }
        finally
        {
            _running = false;
            IsBusy = false;
            RunCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void ToggleAll()
    {
        var open = !FileGroups.Any(group => group.IsOpen);

        _itemsPaused = true;
        foreach(var group in FileGroups)
        {
            group.IsOpen = open;
        }

        _itemsPaused = false;
        _items.Sync(FileGroups);
    }

    [RelayCommand]
    private void TogglePanel()
    {
        PanelShown = !PanelShown;
    }

    [RelayCommand]
    private void OpenSettingsFile()
    {
        OpenFileRequested?.Invoke(_folder.SettingsPath);
    }

    [RelayCommand]
    private void TogglePicker()
    {
        if(!IsBusy)
            Picker.IsOpen = !Picker.IsOpen;
    }

    [RelayCommand]
    private void PickEntry(FolderPickerEntryViewModel entry)
    {
        switch(entry.Kind)
        {
            case FolderPickerEntryKind.Whole:
                UseTarget(string.Empty);
                break;
            case FolderPickerEntryKind.Recent:
                UseTarget(entry.Path);
                break;
            default:
                Picker.IsOpen = false;
                ChooseRequested?.Invoke(entry.Kind == FolderPickerEntryKind.ChooseFolder);
                break;
        }
    }

    [RelayCommand]
    private void ClearRule()
    {
        if(ChosenRule == null)
            return;

        ChosenRule = null;
        ApplyRule();
        RefreshPanelFiles();
    }

    private void ChooseRule(RuleRowViewModel row)
    {
        ChosenRule = ChosenRule == row.RuleId ? null : row.RuleId;
        ApplyRule();
        RefreshPanelFiles();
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
            RuleRows = RuleRows,
            RulesHead = RulesHead,
            ChosenRule = ChosenRule,
            ShowAllText = ShowAllText,
            Result = _result,
            RuleInfos = _ruleInfos,
            ResultTarget = _resultTarget,
            ResultLabel = _resultLabel,
            StartsOpen = _startsOpen,
            Reasons = Reasons,
            CleanPushLine = CleanPushLine
        };
    }

    private void Restore(ReviewState state, ReviewKind kind)
    {
        BannerText = null;
        if(state == null)
        {
            Blank(kind);
            return;
        }

        Verdict = state.Verdict;
        HasResult = state.HasResult;
        FileGroups = state.FileGroups;
        Panel = state.Panel;
        FilesLine = state.FilesLine;
        OpenAllText = state.OpenAllText;
        RuleRows = state.RuleRows;
        RulesHead = state.RulesHead;
        ChosenRule = state.ChosenRule;
        ShowAllText = state.ShowAllText;
        _result = state.Result;
        _ruleInfos = state.RuleInfos;
        _resultTarget = state.ResultTarget;
        _resultLabel = state.ResultLabel;
        _startsOpen = state.StartsOpen;
        Reasons = state.Reasons;
        CleanPushLine = state.CleanPushLine;
        OnPropertyChanged(nameof(CanCopyAll));
    }

    private void Blank(ReviewKind kind)
    {
        Verdict = kind switch
        {
            ReviewKind.Folder => ReviewVerdicts.NoFolderYet(),
            ReviewKind.Staged => VerdictViewModel.Blank(VerdictKind.NoReview, "No review yet", "Review the staged changes to see what the next commit would meet."),
            ReviewKind.Push => ReviewVerdicts.Starting(),
            _ => ReviewVerdicts.Starting()
        };

        HasResult = false;
        FileGroups = new List<FileGroupViewModel>();
        Panel = ReviewPanelViewModel.None();
        FilesLine = string.Empty;
        OpenAllText = "Open all";
        RuleRows = new List<RuleRowViewModel>();
        RulesHead = string.Empty;
        ChosenRule = null;
        ShowAllText = string.Empty;
        _result = null;
        _ruleInfos = new Dictionary<Finding, RuleInfo>();
        _resultTarget = string.Empty;
        _resultLabel = string.Empty;
        Reasons = ReviewReasonsViewModel.None();
        CleanPushLine = string.Empty;
        OnPropertyChanged(nameof(CanCopyAll));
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
        if(kind == ReviewKind.Folder)
            return Choices[2];

        return kind == ReviewKind.Staged ? Choices[1] : Choices[0];
    }

    private ReviewKind KindOf(ReviewChoiceViewModel choice)
    {
        if(ReferenceEquals(choice, Choices[2]))
            return ReviewKind.Folder;

        return ReferenceEquals(choice, Choices[1]) ? ReviewKind.Staged : ReviewKind.Push;
    }

    /// <summary>
    /// The short id of the commit a review named when it took its snapshot; empty when the repository has no commit.
    /// </summary>
    private static string ShortCommit(ReviewResult result)
    {
        var commit = result.CommitReviewed;

        return commit.Length > _shortCommit ? commit[.._shortCommit] : commit;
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

        if(KindOf(SelectedChoice) == ReviewKind.Staged)
        {
            ShowStagedResult(ran.Result, ran.Rules, ran.Staged);
        }
        else if(ran.Scope == null)
        {
            ShowFolderResult(ran.Result, ran.Rules, target);
        }
        else
        {
            ShowResult(ran.Result, ran.Rules, ran.Scope);
        }
    }

    private void ShowResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, PushScopeAnswer scope)
    {
        _result = result;
        _ruleInfos = rules;
        var refs = scope.Scope?.PushedRefs.Refs;
        var commit = refs is { Count: > 0 } ? refs[0].LocalObject : string.Empty;

        _pushCommit = commit.Length > _shortCommit ? commit[.._shortCommit] : commit;
        _startsOpen = result.Findings.Count <= StartOpenUpTo;
        var groups = BuildGroups(result, rules, null, ReviewKind.Push);

        SetFiles(groups);
        BuildFileLists(result, groups, ReviewKind.Push);
        Reasons = ReviewReasonsViewModel.Of(result, OpenDoctorFromReview);
        FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        Verdict = _verdicts.Describe(result, ReviewFileRows.FilesOf(groups));
        BlockingCount = result.Findings.Count(finding => finding.Severity == Severity.Block);
        HasResult = true;
        UpdateOpenAllText();
    }

    private void ShowStagedResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, StagedAnswer staged)
    {
        _result = result;
        _ruleInfos = rules;
        _stagedTreeAtRun = result.TreeReviewed;
        _stagedBaseAtRun = result.BaseTreeReviewed;
        _stagedCommit = ShortCommit(result);
        StagedChanged = false;
        _startsOpen = result.Findings.Count <= StartOpenUpTo;
        var groups = BuildGroups(result, rules, null, ReviewKind.Staged);

        SetFiles(groups);
        BuildFileLists(result, groups, ReviewKind.Staged);
        Reasons = ReviewReasonsViewModel.Of(result, OpenDoctorFromReview);
        FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        Verdict = _verdicts.DescribeStaged(result, ReviewFileRows.FilesOf(groups), staged, _stagedCommit);
        BlockingCount = result.Findings.Count(finding => finding.Severity == Severity.Block);
        HasResult = true;
        UpdateOpenAllText();
        NotifyRunButton();
        OnPropertyChanged(nameof(ShowsStagedChanged));
    }

    /// <summary>
    /// Where the lines a finding shows come from: the commit of a push, the index, or the last commit of a folder.
    /// </summary>
    private CodeOrigin OriginOf(ReviewResult result, ReviewKind kind)
    {
        var commit = kind switch
        {
            ReviewKind.Push => _pushCommit,
            ReviewKind.Folder => _folderCommit,
            ReviewKind.Staged => _stagedCommit,
            _ => string.Empty
        };

        return new CodeOrigin(kind, commit, result.Repository?.WorkFolder ?? _folder.FolderPath, () => EditorName, OpenSourceAt);
    }

    private void OpenSourceAt(string path, int line)
    {
        OpenLineRequested?.Invoke(path, line);
    }

    private void ShowFolderResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, string target)
    {
        _result = result;
        _ruleInfos = rules;
        _folderCommit = ShortCommit(result);
        _resultTarget = target;
        _resultLabel = Picker.LabelOf(target);
        if(target.Length > 0)
            Picker.Remember(target);

        _startsOpen = result.Findings.Count <= StartOpenUpTo;
        ChosenRule = null;
        BuildRuleRows(result, rules);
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
            group.PropertyChanged += (_, e) =>
            {
                if(e.PropertyName != nameof(FileGroupViewModel.IsOpen))
                    return;

                UpdateOpenAllText();
                if(!_itemsPaused)
                    _items.Sync(FileGroups);
            };
        }

        FileGroups = groups;
        UpdateOpenAllText();
    }

    private List<FileGroupViewModel> BuildGroups(ReviewResult result, Dictionary<Finding, RuleInfo> rules, string onlyRule, ReviewKind kind)
    {
        var groups = new List<FileGroupViewModel>();

        foreach(var byFile in result.Findings.GroupBy(finding => finding.File ?? ReviewFileRows.NoFileGroup, StringComparer.Ordinal))
        {
            var models = byFile.Where(finding => onlyRule == null || finding.RuleId == onlyRule)
                .Select(finding => FindingModel(result, finding, byFile, rules[finding], kind)).ToList();

            if(models.Count > 0)
                groups.Add(new FileGroupViewModel(byFile.Key, models, _startsOpen));
        }

        return groups.OrderByDescending(group => group.Total).ThenBy(group => group.Path, StringComparer.Ordinal).ToList();
    }

    private FindingViewModel FindingModel(ReviewResult result, Finding finding, IEnumerable<Finding> fileFindings, RuleInfo rule, ReviewKind kind)
    {
        var session = _fixSessions.GetOrCreateValue(result);

        if(session.Models.TryGetValue(finding, out var model))
            return model;

        Func<Task<FixAnswer>> prepare = null;
        var tree = result.TreeOf(finding);

        if(_fixes != null && result.Repository != null && tree != null && finding.Source == FindingSource.EditorConfig)
        {
            var request = new FixRequest(result.Repository, tree, finding);

            prepare = () => session.PrepareAsync(_fixes, request);
        }

        model = new FindingViewModel(finding, fileFindings, rule, result.SourceOf(finding), false,
            _showRule, kind != ReviewKind.Push, () => Clipboard, OpenConfigLine, _fixes, prepare)
        {
            IsStagedReview = kind == ReviewKind.Staged,
            Origin = OriginOf(result, kind)
        };
        session.Models.Add(finding, model);
        session.UpdateFinding(finding, model);
        model.FixFinished += (completed, fix) =>
        {
            var covered = session.RecordFix(fix, tree, result);

            if(!ReferenceEquals(_result, result) || _running)
                return;

            AppliedFixes.Add(covered);
            foreach(var group in FileGroups)
            {
                group.RefreshFixedCount();
            }

            FocusNextFinding(completed);
        };
        model.IsOpen = _startsOpen && finding.Severity == Severity.Block && !model.IsFixed;
        return model;
    }

    private void FocusNextFinding(FindingViewModel completed)
    {
        var rows = FileGroups.SelectMany(group => group.Findings.Select(finding => (Group: group, Finding: finding))).ToList();
        var index = rows.FindIndex(row => ReferenceEquals(row.Finding, completed));
        var next = rows.Skip(index + 1).FirstOrDefault(row => !row.Finding.IsFixed);

        if(next.Finding == null)
            next = rows.Take(index).FirstOrDefault(row => !row.Finding.IsFixed);

        if(next.Finding != null)
        {
            next.Group.IsOpen = true;
            FindingFocusRequested?.Invoke(next.Finding);
            return;
        }

        if(index >= 0)
            FindingFocusRequested?.Invoke(completed);
    }

    /// <summary>
    /// The findings the page shows: all of them, or the rule's own while a rule is chosen in a folder review.
    /// </summary>
    private IReadOnlyList<Finding> FindingsShown()
    {
        if(_result == null)
            return new List<Finding>();

        return ChosenRule == null ? _result.Findings : _result.Findings.Where(finding => finding.RuleId == ChosenRule).ToList();
    }

    private string BuildAllPrompt()
    {
        return AgentPrompt.ForReview(new ReviewPromptRequest
        {
            Findings = FindingsShown(),
            SourceOf = finding => _result?.SourceOf(finding),
            RuleOf = finding => _ruleInfos.GetValueOrDefault(finding)?.Prompt,
            IsIncomplete = _result?.Outcome == ReviewOutcome.Incomplete,
            Coverage = _result?.Coverage
        });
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

    private void BuildRuleRows(ReviewResult result, Dictionary<Finding, RuleInfo> rules)
    {
        var counts = result.CountByRule();
        var most = counts.Count == 0 ? 1 : counts.Max(count => count.Count);
        var hasBars = counts.Select(count => count.Count).Distinct().Count() > 1;
        var rows = new List<RuleRowViewModel>();

        foreach(var count in counts)
        {
            var isBlock = result.Findings.Any(finding => finding.RuleId == count.RuleId && finding.Severity == Severity.Block);
            var title = rules.Where(entry => entry.Key.RuleId == count.RuleId).Select(entry => entry.Value.Title)
                .FirstOrDefault(text => text.Length > 0) ?? count.RuleId;

            rows.Add(new RuleRowViewModel(count.RuleId, title, count.Count, isBlock, (double)count.Count / most, hasBars, ChooseRule));
        }

        RuleRows = rows;
    }

    /// <summary>
    /// Shows the folder result again for the rule chosen, or for all: the files and their tallies, the line above them, the
    /// heading and its counts, the head of the count by rule and the rows that step back.
    /// </summary>
    private void ApplyRule()
    {
        if(_result == null)
            return;

        foreach(var row in RuleRows)
        {
            row.IsChosen = row.RuleId == ChosenRule;
            row.IsSteppedBack = ChosenRule != null && !row.IsChosen;
        }

        var groups = BuildGroups(_result, _ruleInfos, ChosenRule, ReviewKind.Folder);

        SetFiles(groups);
        var total = _result.Findings.Count;

        ShowAllText = $"Show all {total}";
        RulesHead = ChosenRule == null ? (RuleRows.Count == 1 ? "1 rule has findings" : $"{RuleRows.Count} rules have findings") : $"1 of {RuleRows.Count} rules shown";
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
            ClearRule = ClearRuleCommand
        });
    }

    private void ShowFile(FileGroupViewModel group)
    {
        group.IsOpen = true;
        FileRevealRequested?.Invoke(group);
    }

    partial void OnFileGroupsChanged(IReadOnlyList<FileGroupViewModel> value)
    {
        _items.Sync(FileGroups);
    }

    /// <summary>
    /// Makes the list the page shows match the files: the rows that stay are kept (and so are their controls), the others come and go.
    /// </summary>
    partial void OnIsOnePaneChanged(bool value)
    {
        _items.Sync(FileGroups);
    }

    partial void OnPanelShownChanged(bool value)
    {
        _items.Sync(FileGroups);
    }

    private void UpdateOpenAllText()
    {
        OpenAllText = FileGroups.Any(group => group.IsOpen) ? "Fold all" : "Open all";
    }
}