using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CF.App.Shell;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Exemptions;

/// <summary>
/// The Exemptions screen: every line of the last commit that sets a rule aside, by file with the most first, the count by rule beside
/// it, and the rule chosen there. The commit is scanned when the screen opens and on F5, off the interface's thread, and the scan is
/// cancelled when the screen moves on. What the screen counts and says comes from <see cref="ExemptionCounts"/>, as the command's does.
/// </summary>
internal sealed partial class ExemptionsViewModel : ObservableObject, IScreenModel
{
    private static int Fewest { get; } = 20;
    private static int MostFiles { get; } = 50;
    private static readonly TimeSpan _ringAfter = TimeSpan.FromMilliseconds(400);

    private readonly IExemptionService _exemptions;
    private readonly IRuleService _rules;
    private readonly OpenedFolder _folder;
    private readonly Action<string> _openRule;
    private readonly Action<string, string> _narrow;

    private CancellationTokenSource _scanning;
    private ExemptionScan _scan;
    private ExemptionCounts _all = new ExemptionCounts(Array.Empty<ExemptionEntry>());
    private ExemptionCounts _narrowed = new ExemptionCounts(Array.Empty<ExemptionEntry>());
    private ExemptionCounts _visible = new ExemptionCounts(Array.Empty<ExemptionEntry>());
    private Dictionary<string, ExemptionRuleInfo> _ruleInfos = new Dictionary<string, ExemptionRuleInfo>(StringComparer.Ordinal);
    private Dictionary<string, int> _inFile = new Dictionary<string, int>(StringComparer.Ordinal);
    private ExemptionFilter _filter = ExemptionFilter.None;
    private string _filterRuleId;
    private bool _showsAllFiles;
    private bool _rebuilding;

    public ExemptionsViewModel(ExemptionsParts parts)
    {
        Items.Add(new ExemptionHeadViewModel(this));
        _exemptions = parts.Exemptions;
        _rules = parts.Rules;
        _folder = parts.Folder;
        _openRule = parts.OpenRule;
        _narrow = parts.Narrow;
    }

    /// <summary>
    /// The window opens the file at a line in the program the system uses for it: the working folder's file, not the commit's.
    /// </summary>
    public event Action<string, int> OpenLineRequested;

    /// <summary>
    /// Ctrl+F: the keyboard goes to the search.
    /// </summary>
    public event Action FocusSearchRequested;

    /// <summary>
    /// What a person can be told about the last scan.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsList), nameof(ShowsEmptyBlock), nameof(ShowsNothingToScan), nameof(ShowsFailure), nameof(ShowsNoExemption), nameof(EmptyHeading), nameof(EmptyLead))]
    public partial ExemptionsState State { get; private set; } = ExemptionsState.Scanning;

    /// <summary>
    /// The scan has run for 400 ms: the busy ring and "Reading the last commit" stand in the summary's place.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSummary))]
    public partial bool ShowsScanning { get; private set; }

    [ObservableProperty]
    public partial string Meta { get; private set; }

    [ObservableProperty]
    public partial string FailureText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SummaryMarked { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ButtonText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNothingFound), nameof(HasFiles), nameof(NothingFoundText))]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFiles))]
    public partial string FilesLine { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string OpenAllText { get; private set; } = "Open all";

    [ObservableProperty]
    public partial ChosenRuleViewModel Chosen { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ExemptionRuleRowViewModel> RuleRows { get; private set; } = Array.Empty<ExemptionRuleRowViewModel>();

    [ObservableProperty]
    public partial IReadOnlyList<object> RulePanelItems { get; private set; } = Array.Empty<object>();

    [ObservableProperty]
    public partial string RulesHead { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string FilterText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ClearName { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelIsListed), nameof(PanelToggleText))]
    public partial bool IsOnePane { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelIsListed), nameof(PanelToggleText))]
    public partial bool PanelShown { get; set; }

    /// <summary>
    /// The flat list of the page: the head, each file's line, its exemptions while it is open, and the tail.
    /// </summary>
    public ObservableCollection<ExemptionListItem> Items { get; } = new ObservableCollection<ExemptionListItem>();

    public bool ShowsList
    {
        get { return State == ExemptionsState.Listed; }
    }

    public bool ShowsNoExemption
    {
        get { return State == ExemptionsState.NoExemption; }
    }

    public bool ShowsNothingToScan
    {
        get { return State == ExemptionsState.NoCommit; }
    }

    public bool ShowsFailure
    {
        get { return State == ExemptionsState.Failed; }
    }

    /// <summary>
    /// The block that takes the sheet's room: no exemption, no commit yet, or a commit that could not be read.
    /// </summary>
    public bool ShowsEmptyBlock
    {
        get
        {
            return State == ExemptionsState.NoExemption
                || State == ExemptionsState.NoCommit
                || State == ExemptionsState.Failed;
        }
    }

    public string EmptyHeading
    {
        get
        {
            switch(State)
            {
                case ExemptionsState.NoCommit:
                    return ExemptionWords.NoCommitTitle;
                case ExemptionsState.Failed:
                    return "The last commit could not be read";
                case ExemptionsState.Scanning:
                case ExemptionsState.Listed:
                case ExemptionsState.NoExemption:
                    return ExemptionWords.EmptyTitle;
                default:
                    throw new ArgumentOutOfRangeException(nameof(State));
            }
        }
    }

    public string EmptyLead
    {
        get
        {
            switch(State)
            {
                case ExemptionsState.NoCommit:
                    return _scan != null && _scan.NoCommitSentence != null ? _scan.NoCommitSentence : string.Empty;
                case ExemptionsState.Failed:
                    return FailureText;
                case ExemptionsState.Scanning:
                case ExemptionsState.Listed:
                case ExemptionsState.NoExemption:
                    return ExemptionWords.EmptySentence;
                default:
                    throw new ArgumentOutOfRangeException(nameof(State));
            }
        }
    }

    public string EmptyExample
    {
        get { return ShowsNoExemption ? ExemptionWords.EmptyExample : string.Empty; }
    }

    /// <summary>
    /// The summary stands unless the scan has run long enough to show its ring in its place.
    /// </summary>
    public bool ShowsSummary
    {
        get { return !ShowsScanning; }
    }

    public bool HasButton
    {
        get { return ButtonText.Length > 0; }
    }

    public bool HasFilter
    {
        get { return _filter != ExemptionFilter.None; }
    }

    public bool FilterIsRule
    {
        get { return _filter == ExemptionFilter.Rule; }
    }

    public bool FilterIsWithoutReason
    {
        get { return _filter == ExemptionFilter.WithoutReason; }
    }

    public bool HasChosen
    {
        get { return Chosen != null; }
    }

    public bool HasSearch
    {
        get { return SearchText.Length > 0; }
    }

    /// <summary>
    /// The search finds nothing in what the filter shows.
    /// </summary>
    public bool HasNothingFound
    {
        get { return HasSearch && _visible.Entries == 0 && _narrowed.Entries > 0; }
    }

    public string NothingFoundText
    {
        get { return $"“{SearchText}”"; }
    }

    public bool HasFiles
    {
        get { return FilesLine.Length > 0 && !HasNothingFound; }
    }

    public bool PanelIsListed
    {
        get { return !IsOnePane || PanelShown; }
    }

    public string PanelToggleText
    {
        get { return PanelShown ? "Hide" : "Show"; }
    }

    /// <summary>
    /// The screen is shown: the last commit is scanned.
    /// </summary>
    public async Task ShownAsync()
    {
        await ScanAsync();
    }

    /// <summary>
    /// The screen moves on: a scan that is still reading is cancelled.
    /// </summary>
    public void Left()
    {
        if(_scanning != null)
            _scanning.Cancel();
    }

    /// <summary>
    /// Reads the last commit again off the interface's thread. While it reads, the screen keeps what it showed last; after 400 ms the
    /// summary gives way to the ring. A scan that is overtaken by a later one, or cancelled, changes nothing.
    /// </summary>
    public async Task ScanAsync()
    {
        if(_scanning != null)
            _scanning.Cancel();

        var cancellation = new CancellationTokenSource();

        _scanning = cancellation;
        if(_scan == null)
            State = ExemptionsState.Scanning;

        var scanWork = new ExemptionScanWork(Read, cancellation.Token);
        var work = Task.Run(scanWork.Run, cancellation.Token);

        try
        {
            if(await Task.WhenAny(work, Task.Delay(_ringAfter, cancellation.Token)) != work && !work.IsCompleted)
                ShowsScanning = true;
        }
        catch(OperationCanceledException)
        {
            // the screen moved on while the ring was still waiting: the read below ends the same way
        }

        var result = (ExemptionsReadResult)null;

        try
        {
            result = await work;
        }
        catch(OperationCanceledException)
        {
            result = null;
        }

        if(!ReferenceEquals(_scanning, cancellation))
            return;

        ShowsScanning = false;
        _scanning = null;
        cancellation.Dispose();
        if(result != null)
            Take(result);
    }

    /// <summary>
    /// F5 scans the last commit again.
    /// </summary>
    [RelayCommand]
    private void Again()
    {
        _ = ScanAsync();
    }

    /// <summary>
    /// Esc ends a chosen rule or the "without a reason" view. True when it did.
    /// </summary>
    public bool EscapePressed()
    {
        if(!HasFilter)
            return false;

        ClearFilter();
        return true;
    }

    public void FocusSearch()
    {
        var handler = FocusSearchRequested;

        if(handler != null)
            handler();
    }

    [RelayCommand]
    private void ShowWithoutReason()
    {
        SetFilter(ExemptionFilter.WithoutReason, null);
    }

    [RelayCommand]
    private void ClearFilter()
    {
        SetFilter(ExemptionFilter.None, null);
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private void TogglePanel()
    {
        PanelShown = !PanelShown;
    }

    [RelayCommand]
    private void ToggleAll()
    {
        var files = ListedFiles();
        var open = HasFoldedFile();

        foreach(var file in files)
        {
            file.IsOpen = open;
        }

        OpenAllText = open ? "Fold all" : "Open all";
    }

    partial void OnSearchTextChanged(string value)
    {
        Rebuild();
    }

    private void SetFilter(ExemptionFilter filter, string ruleId)
    {
        _filter = filter;
        _filterRuleId = ruleId;
        _showsAllFiles = false;
        Rebuild();
    }

    private void ChooseRule(ExemptionRuleRowViewModel row)
    {
        if(row.IsChosen)
        {
            ClearFilter();
        }
        else
        {
            SetFilter(ExemptionFilter.Rule, row.RuleId);
        }
    }

    private ExemptionsReadResult Read(CancellationToken cancellationToken)
    {
        if(_exemptions == null)
            return null;

        try
        {
            var scan = _exemptions.Scan(_folder.FolderPath, true, cancellationToken);

            return new ExemptionsReadResult(scan, null, scan.HasNoCommit ? new Dictionary<string, ExemptionRuleInfo>(StringComparer.Ordinal) : ReadRules());
        }
        catch(ExemptionScanException exception)
        {
            return new ExemptionsReadResult(null, exception.Message, new Dictionary<string, ExemptionRuleInfo>(StringComparer.Ordinal));
        }
    }

    /// <summary>
    /// The rules the repository has, team rules and rules of .editorconfig, by id. A file that cannot be read leaves them out: an
    /// exemption that names a rule that is not found is listed with its id alone.
    /// </summary>
    private Dictionary<string, ExemptionRuleInfo> ReadRules()
    {
        var infos = new Dictionary<string, ExemptionRuleInfo>(StringComparer.Ordinal);

        if(_rules == null)
            return infos;

        try
        {
            foreach(var listing in _rules.ListFileRules(_folder.SettingsPath))
            {
                foreach(var rule in listing.Rules)
                {
                    infos.TryAdd(rule.Id, ExemptionRuleInfo.File(rule));
                }
            }
        }
        catch(RuleChangeException)
        {
            // what .editorconfig says cannot be read: its rules are listed with their ids alone
        }

        try
        {
            foreach(var rule in _rules.ListRules(_folder.SettingsPath))
            {
                infos[rule.Id] = ExemptionRuleInfo.Team(rule);
            }
        }
        catch(SettingsException)
        {
            // the settings file cannot be read: the team's rules are listed with their ids alone
        }

        return infos;
    }

    private void Take(ExemptionsReadResult result)
    {
        _scan = result.Scan;
        _ruleInfos = result.Rules;
        FailureText = result.Failure != null ? result.Failure : string.Empty;
        Meta = result.Scan != null && !result.Scan.HasNoCommit ? result.Scan.HeadLine : null;
        if(result.Scan == null)
        {
            State = result.Failure == null ? ExemptionsState.Scanning : ExemptionsState.Failed;
        }
        else if(result.Scan.HasNoCommit)
        {
            State = ExemptionsState.NoCommit;
        }
        else
        {
            State = result.Scan.Exemptions.Count == 0 ? ExemptionsState.NoExemption : ExemptionsState.Listed;
        }

        _all = new ExemptionCounts(ExemptionRows.ScanExemptions(result.Scan));
        _inFile = ExemptionRows.CountPerFile(_all.Files);
        if(_filter == ExemptionFilter.Rule && !ExemptionRows.HasRule(_all.Rules, _filterRuleId))
        {
            _filter = ExemptionFilter.None;
            _filterRuleId = null;
        }

        Rebuild();
    }

    private ExemptionRuleInfo InfoOf(string ruleId)
    {
        return _ruleInfos.TryGetValue(ruleId, out var info) ? info : ExemptionRuleInfo.Unknown(ruleId);
    }

    /// <summary>
    /// Works out what the screen shows from the scan, the filter and the search, and lays the list out again.
    /// </summary>
    private void Rebuild()
    {
        if(_rebuilding)
            return;

        _rebuilding = true;
        try
        {
            var all = ExemptionRows.ScanExemptions(_scan);
            var narrowed = ExemptionRows.FilterEntries(all, _filter, _filterRuleId);

            _narrowed = new ExemptionCounts(narrowed);
            _visible = HasSearch ? new ExemptionCounts(ExemptionRows.MatchingVisibleEntries(_narrowed, SearchText)) : _narrowed;
            ShowSummary();
            ShowPanel();
            ShowChosen();
            ShowFilesLine();
            LayOutItems();
        }
        finally
        {
            _rebuilding = false;
        }

        OnPropertyChanged(nameof(HasNothingFound));
        OnPropertyChanged(nameof(NothingFoundText));
        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(FilterIsRule));
        OnPropertyChanged(nameof(FilterIsWithoutReason));
        OnPropertyChanged(nameof(HasButton));
        OnPropertyChanged(nameof(HasChosen));
    }

    /// <summary>
    /// "28 lines set 8 rules aside, in 17 files" with "2 have no reason" after it; while a view is chosen, the sentence of that view and
    /// its filter piece in the button's place.
    /// </summary>
    private void ShowSummary()
    {
        var total = _all.Entries.ToString(CultureInfo.InvariantCulture);
        var every = $"Show all {total} {(_all.Entries == 1 ? "exemption" : "exemptions")}";

        switch(_filter)
        {
            case ExemptionFilter.WithoutReason:
                SummaryMarked = Bold(_narrowed.WithoutReasonSummary);
                ButtonText = string.Empty;
                FilterText = "without a reason";
                ClearName = every;
                break;
            case ExemptionFilter.Rule:
                SummaryMarked = Bold(_narrowed.SummaryOfRule(_filterRuleId));
                ButtonText = string.Empty;
                FilterText = _filterRuleId;
                ClearName = every;
                break;
            default:
                SummaryMarked = Bold(_all.Summary);
                ButtonText = _all.WithoutReasonButton;
                FilterText = string.Empty;
                ClearName = string.Empty;
                break;
        }
    }

    [GeneratedRegex(@"\b\d+\b")]
    private static partial Regex Numbers();

    private static string Bold(string sentence)
    {
        return Numbers().Replace(sentence, "**$0**");
    }

    private void ShowPanel()
    {
        var most = ExemptionRows.MostRuleCount(_all.Rules);
        var rows = new List<ExemptionRuleRowViewModel>(_all.Rules.Count);
        var isRuleFilter = _filter == ExemptionFilter.Rule;

        foreach(var rule in _all.Rules)
        {
            var matchesFilter = string.CompareOrdinal(rule.RuleId, _filterRuleId) == 0;

            rows.Add(new ExemptionRuleRowViewModel(rule, InfoOf(rule.RuleId), most, ChooseRule)
            {
                IsChosen = isRuleFilter && matchesFilter,
                IsSteppedBack = isRuleFilter && !matchesFilter
            });
        }

        RuleRows = rows;
        var items = new List<object>();

        AddRuleGroup(items, "Custom rules", ExemptionRuleSource.Custom);
        AddRuleGroup(items, "Rules of .editorconfig", ExemptionRuleSource.File);
        AddRuleGroup(items, "Rules the repository does not have", ExemptionRuleSource.Unknown);
        RulePanelItems = items;
        var count = _all.Rules.Count;

        RulesHead = isRuleFilter ? $"1 of {count.ToString(CultureInfo.InvariantCulture)} rules shown" : $"{count.ToString(CultureInfo.InvariantCulture)} {(count == 1 ? "rule" : "rules")}";
    }

    private void AddRuleGroup(List<object> items, string title, ExemptionRuleSource source)
    {
        var rows = new List<ExemptionRuleRowViewModel>();

        foreach(var row in RuleRows)
        {
            if(row.Rule.Source == source)
                rows.Add(row);
        }

        if(rows.Count == 0)
            return;

        items.Add(new ExemptionRuleGroupHeading(title, rows.Count.ToString(CultureInfo.InvariantCulture), source, items.Count > 0));
        items.AddRange(rows);
    }

    private void ShowChosen()
    {
        if(_filter != ExemptionFilter.Rule || _filterRuleId == null)
        {
            Chosen = null;
            return;
        }

        var info = InfoOf(_filterRuleId);
        var action = new ChosenRuleAction(ActOn, info);

        Chosen = new ChosenRuleViewModel(info, _narrowed.Exemptions, action.Run);
    }

    private void ActOn(ExemptionRuleInfo rule)
    {
        if(rule.IsCustom && Chosen != null)
        {
            _narrow(rule.Id, Chosen.StripText);
        }
        else if(rule.IsKnown)
        {
            _openRule(rule.Id);
        }
    }

    private void ShowFilesLine()
    {
        var files = _visible.Files.Count;

        if(files == 0)
        {
            FilesLine = string.Empty;
            return;
        }

        var count = files.ToString(CultureInfo.InvariantCulture);
        var word = files == 1 ? "file" : "files";

        FilesLine = _filter == ExemptionFilter.Rule ? $"{count} {word} with exemptions of {_filterRuleId}, most first" : $"{count} {word}, most exemptions first";
    }

    /// <summary>
    /// The list under the head. Up to 20 exemptions: every file starts open. More: every file starts folded but the first.
    /// Rows start closed, except in the view of those with no reason. Past 50 files the rest wait for "Show".
    /// </summary>
    private void LayOutItems()
    {
        while(Items.Count > 1)
        {
            Items.RemoveAt(Items.Count - 1);
        }

        var allOpen = _visible.Entries <= Fewest;
        var shownCount = _showsAllFiles ? _visible.Files.Count : Math.Min(_visible.Files.Count, MostFiles);

        for(var i = 0; i < shownCount; i++)
        {
            var file = _visible.Files[i];
            var rows = BuildFileRows(file);
            var item = new ExemptionFileViewModel(new ExemptionFileParts
            {
                File = file,
                Rows = rows,
                TotalInFile = _inFile.GetValueOrDefault(file.Path, file.Exemptions.Count),
                StartsOpen = allOpen || i == 0,
                Toggled = FileToggled
            });

            Items.Add(item);
            if(item.IsOpen)
                AddRows(Items.Count, rows);
        }

        if(shownCount > 0)
            Items.Add(TailOf(shownCount));

        OpenAllText = HasFoldedFile() ? "Open all" : "Fold all";
    }

    private List<ExemptionRowViewModel> BuildFileRows(ExemptionFileGroup file)
    {
        var groups = ExemptionRows.GroupRows(file);
        var rows = new List<ExemptionRowViewModel>(groups.Count);

        foreach(var group in groups)
        {
            rows.Add(new ExemptionRowViewModel(new ExemptionRowParts
            {
                Entries = group.Entries,
                Rule = InfoOf(group.RuleId),
                StartsOpen = _filter == ExemptionFilter.WithoutReason,
                OpenLine = OpenLine,
                OpenRule = _openRule
            }));
        }

        return rows;
    }

    private ExemptionTailViewModel TailOf(int shownCount)
    {
        var remaining = _visible.Files.Count - shownCount;

        if(remaining <= 0)
            return new ExemptionTailViewModel(string.Empty, string.Empty, DoNothing);

        var count = remaining.ToString(CultureInfo.InvariantCulture);
        var sharedCount = ExemptionRows.SharedExemptionCount(_visible.Files, shownCount);
        var words = sharedCount.HasValue
            ? $" with {(sharedCount.Value == 1 ? "one exemption" : sharedCount.Value.ToString(CultureInfo.InvariantCulture) + " exemptions")} each"
            : string.Empty;
        var text = $"And {count} more files{words}.";

        return new ExemptionTailViewModel(text, $"Show {count} more files", ShowAllFiles);
    }

    private void ShowAllFiles()
    {
        _showsAllFiles = true;
        Rebuild();
    }

    private static void DoNothing()
    {
    }

    private List<ExemptionFileViewModel> ListedFiles()
    {
        var files = new List<ExemptionFileViewModel>();

        foreach(var item in Items)
        {
            if(item is ExemptionFileViewModel file)
                files.Add(file);
        }

        return files;
    }

    private bool HasFoldedFile()
    {
        foreach(var item in Items)
        {
            if(item is ExemptionFileViewModel file && !file.IsOpen)
                return true;
        }

        return false;
    }

    private void AddRows(int at, IReadOnlyList<ExemptionRowViewModel> rows)
    {
        for(var i = 0; i < rows.Count; i++)
        {
            Items.Insert(at + i, rows[i]);
        }
    }

    /// <summary>
    /// A file was opened or folded: its exemptions come into the list under it or go out of it.
    /// </summary>
    private void FileToggled(ExemptionFileViewModel file)
    {
        if(_rebuilding)
            return;

        var at = Items.IndexOf(file);

        if(at < 0)
            return;

        if(file.IsOpen)
        {
            if(file.Rows.Count > 0 && (at + 1 >= Items.Count || !ReferenceEquals(Items[at + 1], file.Rows[0])))
                AddRows(at + 1, file.Rows);
        }
        else
        {
            foreach(var row in file.Rows)
            {
                Items.Remove(row);
            }
        }

        OpenAllText = HasFoldedFile() ? "Open all" : "Fold all";
    }

    private void OpenLine(ExemptionEntry entry)
    {
        var handler = OpenLineRequested;

        if(handler == null)
            return;

        var root = _scan != null && _scan.WorkFolder != null ? _scan.WorkFolder : _folder.FolderPath;

        handler(Path.Combine(root, entry.File.Replace('/', Path.DirectorySeparatorChar)), entry.Line);
    }
}