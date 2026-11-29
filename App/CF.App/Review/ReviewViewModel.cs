using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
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
/// The Review screen: the bar with its choice and run button, the verdict, the panel (the files of a push, or the count by rule
/// of a folder) and the files with their findings. It holds no logic of the product: the body finds the scope of the push or of
/// the folder and reviews it, this shows the answer. The review runs off the window's thread; the window stays usable and a second
/// press starts nothing. Each kind of review keeps its last result while the program runs; moving the choice starts nothing.
/// </summary>
internal sealed partial class ReviewViewModel : ObservableObject
{
    private static string CleanLine { get; } = "No findings in the reviewed changes. Every file is in the Files panel.";
    private const int _shortCommit = 7;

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
    [NotifyPropertyChangedFor(nameof(IsFolderChosen))]
    public partial ReviewChoiceViewModel SelectedChoice { get; set; }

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
            Clipboard = () => Clipboard
        });
        _items = new ReviewItemList(new ReviewHeadViewModel(this), new ReviewTailViewModel(this));
        _verdicts = new ReviewVerdicts(parts.Clock);
        _execution = new ReviewExecution(parts.Review, folder);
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
        Check.Note = string.Empty;
        var kind = KindOf(newValue);

        Restore(_states.Of(kind), kind);
        NotifyRunButton();
        RuleCount.RefreshShown();
        Pane.RefreshName();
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
        Verdict = VerdictViewModel.Running();
        try
        {
            var ran = await Task.Run(() => _execution.Execute(kind, target));

            Show(ran, before, target);
        }
        catch(Exception exception)
        {
            BannerText = _errors.Record(exception, "The review failed unexpectedly.");
            BannerOffersSettingsFile = false;
            Verdict = before;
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
    private void OpenSettingsFile()
    {
        OpenFileRequested?.Invoke(_folder.SettingsPath);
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

        ShowState(state);
    }

    private void Blank(ReviewKind kind)
    {
        ShowState(ReviewStates.Blank(kind));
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
        return ShortOf(result.CommitReviewed);
    }

    private static string ShortOf(string commit)
    {
        if(commit.Length <= _shortCommit)
            return commit;

        return commit.AsSpan(0, _shortCommit).ToString();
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

        _rows.RememberCommit(ReviewKind.Push, ShortOf(commit));
        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = rules, Kind = ReviewKind.Push });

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
        _lookup.RememberStaged(result);
        _rows.RememberCommit(ReviewKind.Staged, ShortCommit(result));
        StagedChanged = false;
        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = rules, Kind = ReviewKind.Staged });

        SetFiles(groups);
        BuildFileLists(result, groups, ReviewKind.Staged);
        Reasons = ReviewReasonsViewModel.Of(result, OpenDoctorFromReview);
        FilesLine = ReviewFileRows.FilesWithFindingsLine(groups);
        Verdict = _verdicts.DescribeStaged(result, ReviewFileRows.FilesOf(groups), staged, _rows.CommitOf(ReviewKind.Staged));
        BlockingCount = result.Findings.Count(finding => finding.Severity == Severity.Block);
        HasResult = true;
        UpdateOpenAllText();
        NotifyRunButton();
    }

    private void ShowFolderResult(ReviewResult result, Dictionary<Finding, RuleInfo> rules, string target)
    {
        _result = result;
        _ruleInfos = rules;
        _rows.RememberCommit(ReviewKind.Folder, ShortCommit(result));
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
        FileRevealRequested?.Invoke(group);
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
        OpenAllText = FileGroups.Any(group => group.IsOpen) ? "Fold all" : "Open all";
    }
}