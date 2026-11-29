using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using CF.App.Parts;
using CF.App.Rules.Page;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules;

/// <summary>
/// The Rules screen: the list of the team's rules with its search and its filter, and the banner for a settings file that
/// cannot be read or written. It holds no logic of the product: it asks the rule service and shows the answer. What belongs to
/// one region of the screen is a part of its own: the setup, the two groups of the list, the new rule being written, which rule
/// is open, and the strip that offers to bring a removed rule back.
/// </summary>
internal sealed partial class RulesViewModel : ObservableObject, IRuleChanges, IDisposable
{
    private readonly IRuleService _rules;
    private readonly OpenedFolder _folder;
    private readonly RuleWrites _writes;
    private readonly ISettingsChangeSource _watcher;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText), nameof(ShowsSearchHint))]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial FilterSegmentViewModel SelectedFilter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedRule), nameof(SelectedFileRule), nameof(CurrentPage), nameof(ShowsPage), nameof(ShowsFilePage), nameof(ShowsList), nameof(ShowsNoRuleBlock))]
    public partial RuleListItemViewModel SelectedItem { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentPage), nameof(ShowsPage), nameof(ShowsFilePage), nameof(ShowsList), nameof(ShowsNoRuleBlock))]
    public partial bool IsDraftOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPage), nameof(ShowsFilePage), nameof(ShowsList))]
    public partial bool IsPageOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBanner))]
    public partial string BannerText { get; set; }

    [ObservableProperty]
    public partial bool CanOpenSettingsFile { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPage), nameof(ShowsFilePage), nameof(ShowsList), nameof(ShowsNoRuleBlock))]
    public partial bool IsOnePane { get; set; }

    [ObservableProperty]
    public partial bool HasNoMatch { get; set; }

    [ObservableProperty]
    public partial string NoMatchText { get; set; } = string.Empty;

    public RulesViewModel(RulesParts parts)
    {
        _rules = parts.Rules;
        _folder = parts.Folder;
        _writes = new RuleWrites(parts.Rules, parts.Folder, parts.Clock, Reload);
        Opening = new RuleOpening(this);
        Undo = new RulesUndoViewModel(this);
        Draft = new NewRuleDraft(this, parts.Catalog);
        Setup = new RulesSetupViewModel(this, parts);
        Setup.PropertyChanged += OnSetupChanged;
        Team = new TeamRulesGroup(this, parts);
        FileRules = new FileRulesGroup(this, parts);
        FileRules.Arrived += OnFileRulesArrived;
        Filters = new List<FilterSegmentViewModel>
        {
            new FilterSegmentViewModel(RuleFilter.All, "All"),
            new FilterSegmentViewModel(RuleFilter.Blocks, "Blocks"),
            new FilterSegmentViewModel(RuleFilter.Warns, "Warns"),
            new FilterSegmentViewModel(RuleFilter.Off, "Off")
        };
        SelectedFilter = Filters[0];
        _watcher = parts.SettingsChanges;

        if(_watcher != null)
            _watcher.Changed += ReloadSettings;

        Reload();
        FileRules.Reload();
    }

    /// <summary>
    /// Raised when a person asks to open the settings file in the program the system uses for it.
    /// </summary>
    public event Action<string> OpenFileRequested;

    /// <summary>
    /// Raised on the interface's thread each time the rules of .editorconfig have been listed and are in the list.
    /// </summary>
    public event Action FileRulesArrived;

    /// <summary>
    /// Raised when a rule that was new is saved and the list shows it beside its page.
    /// </summary>
    public event Action<TeamRuleRowViewModel> DraftSaved;

    /// <summary>The banner's words when Duplicate finds a new rule begun and not saved.</summary>
    public static string UnfinishedDraftText { get; } = "Save or discard the new rule you began before duplicating another.";

    /// <summary>
    /// What the screen says while the repository has no settings file, and the button that writes one.
    /// </summary>
    public RulesSetupViewModel Setup { get; }

    /// <summary>
    /// The first group of the list: the team's own rules, as the settings file holds them.
    /// </summary>
    public TeamRulesGroup Team { get; }

    /// <summary>
    /// The second group of the list: the rules the repository's own .editorconfig sets, and the one page that shows them.
    /// </summary>
    public FileRulesGroup FileRules { get; }

    /// <summary>
    /// The new rule that is being written.
    /// </summary>
    public NewRuleDraft Draft { get; }

    /// <summary>
    /// Which rule is open, and how another screen sends a person to one.
    /// </summary>
    public RuleOpening Opening { get; }

    /// <summary>
    /// The strip that offers to bring a removed rule back.
    /// </summary>
    public RulesUndoViewModel Undo { get; }

    /// <summary>
    /// Everything in the list, in the order it is drawn: headings, rows and the lines of words between them.
    /// </summary>
    public ObservableCollection<RuleListItemViewModel> Items { get; } = new ObservableCollection<RuleListItemViewModel>();

    /// <summary>
    /// The four segments of the filter.
    /// </summary>
    public IReadOnlyList<FilterSegmentViewModel> Filters { get; }

    /// <summary>
    /// The picture of a rule that the block shows: the sample first rule.
    /// </summary>
    public RuleSpecimenViewModel Specimen { get; } = new RuleSpecimenViewModel();

    /// <summary>
    /// What names the files of a pattern in the picker of a path. Left out, a path picker lists no file.
    /// </summary>
    public ILanguageService PathFiles { get; set; }

    /// <summary>
    /// Whether the settings file has been read once, so that what the list shows is not a guess.
    /// </summary>
    public bool HasLoaded { get; private set; }

    /// <summary>
    /// Whether both groups have been read, so that the counts of the filter are not a guess.
    /// </summary>
    public bool RuleCountsAreKnown
    {
        get
        {
            return HasLoaded && FileRules.IsRead;
        }
    }

    /// <summary>
    /// How many rules the settings file holds.
    /// </summary>
    public int TeamRuleCount
    {
        get
        {
            return Team.Definitions.Count;
        }
    }

    /// <summary>
    /// Whether the search or the filter narrows the list.
    /// </summary>
    public bool IsListFiltered
    {
        get
        {
            return SelectedFilter.Filter != RuleFilter.All || SearchText.Trim().Length > 0;
        }
    }

    public bool HasSearchText
    {
        get
        {
            return SearchText.Length > 0;
        }
    }

    public bool ShowsSearchHint
    {
        get
        {
            return SearchText.Length == 0;
        }
    }

    public bool HasBanner
    {
        get
        {
            return BannerText != null;
        }
    }

    /// <summary>
    /// The rule that is selected, or nothing when a heading is or nothing is.
    /// </summary>
    public TeamRuleRowViewModel SelectedRule
    {
        get
        {
            return Opening.OpenItem as TeamRuleRowViewModel;
        }
    }

    /// <summary>
    /// The rule of .editorconfig that is selected, or nothing.
    /// </summary>
    public FileRuleRowViewModel SelectedFileRule
    {
        get
        {
            return Opening.OpenItem as FileRuleRowViewModel;
        }
    }

    /// <summary>
    /// The page of the rule that is open: the new rule being written, or the page of the selected rule.
    /// </summary>
    public RulePageViewModel CurrentPage
    {
        get
        {
            if(IsDraftOpen)
                return Draft.Page;

            if(SelectedRule == null)
                return null;

            return Team.PageOf(SelectedRule.Id);
        }
    }

    /// <summary>
    /// Whether the page is drawn: beside the list in two panes, and in one pane only after a rule was opened.
    /// </summary>
    public bool ShowsPage
    {
        get
        {
            return (CurrentPage != null || (!IsDraftOpen && SelectedFileRule != null)) && (!IsOnePane || IsPageOpen);
        }
    }

    /// <summary>
    /// Whether the page of a rule of .editorconfig is the one drawn.
    /// </summary>
    public bool ShowsFilePage
    {
        get
        {
            return !IsDraftOpen && SelectedFileRule != null && (!IsOnePane || IsPageOpen);
        }
    }

    /// <summary>
    /// Whether the list is drawn: always in two panes, and in one pane except while the page is over it.
    /// </summary>
    public bool ShowsList
    {
        get
        {
            return !IsOnePane || !ShowsPage;
        }
    }

    /// <summary>
    /// Whether the right pane holds the block that says there is no rule to open: two panes, the rules read, the list with no row to
    /// open. It is what is left when a rule is always opened by itself.
    /// </summary>
    public bool ShowsNoRuleBlock
    {
        get
        {
            return !IsOnePane && (Setup.NeedsSetup || RuleCountsAreKnown) && CurrentPage == null && SelectedFileRule == null;
        }
    }

    /// <summary>
    /// The repository has no rule at all, as against rules that the search or the filter hides.
    /// </summary>
    public bool HasNoRules
    {
        get
        {
            return TeamRuleCount == 0 && FileRules.RuleCount == 0;
        }
    }

    public bool ShowsEmptyRules
    {
        get
        {
            return HasNoRules || (Setup.StartedHere && TeamRuleCount == 0);
        }
    }

    public string NoRuleHeading
    {
        get
        {
            if(ShowsEmptyRules)
                return "No rules yet";

            return "No rule open";
        }
    }

    public string NoRuleLead
    {
        get
        {
            if(ShowsEmptyRules)
                return $"A rule is a sentence. Write the first one for {_folder.Name}.";

            return "Nothing in the list matches. Clear the search or the filter to choose one.";
        }
    }

    /// <inheritdoc />
    public string RepositoryName
    {
        get
        {
            return _folder.Name;
        }
    }

    /// <summary>
    /// The number the filter shows for one of its choices: the rules of both groups that pass it.
    /// </summary>
    public int CountOf(RuleFilter filter)
    {
        foreach(var segment in Filters)
        {
            if(segment.Filter == filter)
                return segment.Count;
        }

        // The four choices of the filter are all in the list.
        return 0;
    }

    /// <summary>
    /// Whether a page is one this list still holds: a page of a rule that is gone is let go of by the view.
    /// </summary>
    public bool Holds(RulePageViewModel page)
    {
        return ReferenceEquals(page, Draft.Page) || Team.HoldsPage(page);
    }

    /// <summary>
    /// Clears the search and the filter and opens both groups, so that every rule is in the list.
    /// </summary>
    public void ShowEveryRule()
    {
        SearchText = string.Empty;
        SelectedFilter = Filters[0];
        Team.Heading.IsExpanded = true;
        FileRules.Heading.IsExpanded = true;
    }

    /// <summary>
    /// Shows the rule with this id: every filter and search is cleared, both groups are opened, the rule is chosen and, in one
    /// pane, its page opens.
    /// </summary>
    public void Reveal(string ruleId)
    {
        Opening.Reveal(ruleId);
    }

    /// <summary>
    /// Opens a team rule that another screen sends here to be narrowed, with a strip that says where it came from and one empty
    /// condition. Nothing is saved.
    /// </summary>
    public void Narrow(string ruleId, NarrowOrigin origin)
    {
        Opening.Narrow(ruleId, origin);
    }

    /// <summary>
    /// The screen was left: the setup stops saying that it wrote the settings file.
    /// </summary>
    public void Left()
    {
        Setup.Left();
    }

    /// <summary>
    /// Raises the request to open a file in the program the system uses for it.
    /// </summary>
    public void RequestOpenFile(string path)
    {
        if(OpenFileRequested != null)
            OpenFileRequested(path);
    }

    /// <summary>
    /// Raises what a change of the open rule changes: which page and which block are drawn.
    /// </summary>
    public void NotifyOpenChanged()
    {
        OnPropertyChanged(nameof(SelectedRule));
        OnPropertyChanged(nameof(SelectedFileRule));
        OnPropertyChanged(nameof(CurrentPage));
        OnPropertyChanged(nameof(ShowsPage));
        OnPropertyChanged(nameof(ShowsFilePage));
        OnPropertyChanged(nameof(ShowsList));
        OnPropertyChanged(nameof(ShowsNoRuleBlock));
        OnPropertyChanged(nameof(HasNoRules));
        OnPropertyChanged(nameof(ShowsEmptyRules));
        OnPropertyChanged(nameof(NoRuleHeading));
        OnPropertyChanged(nameof(NoRuleLead));
    }

    /// <summary>
    /// Tells each row of the team's rules whether its page stands beside it.
    /// </summary>
    public void RefreshBeside()
    {
        Team.MarkBeside(SelectedItem, IsOnePane);
    }

    /// <summary>
    /// Marks the row of the rule whose id the new rule being written has taken.
    /// </summary>
    public void RefreshIdClash()
    {
        var takenId = (string)null;

        if(Draft.Page != null)
        {
            var taken = TakenRule(Draft.Page.Id);

            if(taken != null)
                takenId = taken.Id;
        }

        Team.MarkIdClash(takenId);
    }

    /// <summary>
    /// Takes the banner away when it is the one that says a new rule was begun and not saved.
    /// </summary>
    public void ClearUnfinishedDraftBanner()
    {
        if(BannerText == UnfinishedDraftText)
            BannerText = null;
    }

    public void Dispose()
    {
        Undo.Stop();

        if(_watcher != null)
        {
            _watcher.Changed -= ReloadSettings;
            _watcher.Dispose();
        }

        FileRules.Dispose();
    }

    /// <inheritdoc />
    public void SetEnabled(string ruleId, bool enabled)
    {
        var message = _writes.SetEnabled(ruleId, enabled);

        Accepted(ruleId, message);
    }

    /// <inheritdoc />
    public void SetSeverity(string ruleId, Severity severity)
    {
        var message = _writes.SetSeverity(ruleId, severity);

        Accepted(ruleId, message);
    }

    /// <inheritdoc />
    public string ChangeRule(string ruleId, RuleChange change)
    {
        return _writes.ChangeRule(ruleId, change);
    }

    /// <inheritdoc />
    public string AddRule(RuleDraft draft, string afterRuleId)
    {
        var code = string.Empty;

        if(Draft.Page != null && Draft.Page.TryIt.Code != null)
            code = Draft.Page.TryIt.Code;

        var message = _writes.AddRule(draft, afterRuleId);

        if(message != null)
        {
            Reload();
            return message;
        }

        var saved = Team.PageOf(draft.Id);

        if(saved != null)
            saved.TryIt.Code = code;

        OpenSaved(draft.Id);

        return message;
    }

    /// <inheritdoc />
    public TryAnswer TryChangedRule(string ruleId, RuleChange change, string code)
    {
        return _writes.TryChangedRule(ruleId, change, code);
    }

    /// <inheritdoc />
    public TryAnswer TryNewRule(RuleDraft draft, string code)
    {
        return _writes.TryNewRule(draft, code);
    }

    /// <inheritdoc />
    public void RemoveRule(string ruleId)
    {
        var removed = Team.DefinitionOf(ruleId);
        var before = Team.IdAfter(ruleId);
        var rows = TeamRows();
        var position = IndexOfRow(rows, ruleId);

        if(removed == null)
            return;

        if(!Accepted(ruleId, _writes.RemoveRule(ruleId)))
            return;

        Undo.Offer(new RemovedRule(removed, before));
        IsPageOpen = false;

        var remaining = TeamRows();

        if(remaining.Count == 0)
        {
            SelectedItem = null;
        }
        else
        {
            SelectedItem = remaining[Math.Clamp(position, 0, remaining.Count - 1)];
        }
    }

    /// <inheritdoc />
    public string NewRuleIdProblem(string id)
    {
        return RuleIdNames.Problem(id, Team.Definitions);
    }

    public RuleDefinition TakenRule(string id)
    {
        return RuleIdNames.Taken(id, Team.Definitions);
    }

    public string SuggestedRuleId(string id)
    {
        return RuleIdNames.Suggested(id, Team.Definitions);
    }

    /// <inheritdoc />
    public void DuplicateRule(string ruleId)
    {
        var source = Team.DefinitionOf(ruleId);

        if(source == null)
            return;

        if(Draft.IsDirty)
        {
            // the new rule begun and not saved is kept: it opens again, and the banner says why the copy did not
            NewRule();
            BannerText = UnfinishedDraftText;
            return;
        }

        Draft.BeginCopy(source);
    }

    /// <inheritdoc />
    public PathMatches FindPathFiles(string languageId, string pattern)
    {
        if(PathFiles == null)
            return null;

        return PathFiles.FindFiles(_folder.FolderPath, languageId, pattern);
    }

    /// <inheritdoc />
    public void DiscardDraft()
    {
        Draft.Discard();
    }

    /// <summary>
    /// Opens a page for a new rule, with an identifier no rule has. The new rule that was begun and not saved is the one
    /// that opens again.
    /// </summary>
    public void NewRule()
    {
        if(Setup.IsStarting)
            return;

        Draft.Begin();
    }

    /// <summary>
    /// One pane: the page of the selected rule comes over the list.
    /// </summary>
    public void OpenSelectedRule()
    {
        if(IsDraftOpen || SelectedRule != null || SelectedFileRule != null)
            IsPageOpen = true;
    }

    /// <summary>
    /// Writes the open rule (Ctrl+S), when there is something to write.
    /// </summary>
    public void SaveOpenRule()
    {
        if(CurrentPage != null)
            CurrentPage.AttemptSaveCommand.Execute(null);
    }

    /// <summary>
    /// Reads the settings file again and shows what it says. A file that cannot be read is shown as the banner, and the
    /// rules last read stay in the list.
    /// </summary>
    public void Reload()
    {
        var missing = Setup.MissingSettings();

        if(!missing)
            Setup.SetupError = null;

        try
        {
            if(missing)
            {
                Team.Take(Array.Empty<RuleDefinition>());
            }
            else
            {
                Team.Take(_rules.ListRules(_folder.SettingsPath));
            }

            HasLoaded = true;
            BannerText = null;
            CanOpenSettingsFile = false;
        }
        catch(SettingsException exception)
        {
            ShowBanner(SettingsFileName.FormatError(_folder.SettingsPath, exception));
        }

        Rebuild();

        if(Draft.Page != null)
            Draft.Page.DraftChanged();
    }

    /// <summary>
    /// Builds the list again from what is read: the rows, the counts and the groups, and keeps a rule open.
    /// </summary>
    public void Rebuild()
    {
        Setup.ReadNeed(TeamRuleCount);
        Team.UpdateRows();
        RefreshIdClash();
        UpdateCounts();

        var desired = new List<RuleListItemViewModel>();

        if(HasLoaded)
        {
            desired.AddRange(Team.CreateItems());
            desired.AddRange(FileRules.CreateItems());
        }

        var open = Opening.OpenItem;
        var position = Opening.PositionOf(open);

        ListSync.Apply(Items, desired);
        UpdateNoMatch(desired);
        Opening.Keep(open, position);
    }

    /// <inheritdoc />
    public string SavedWhen(string ruleId)
    {
        return _writes.SavedWhen(ruleId);
    }

    /// <summary>
    /// Puts a removed rule back where it was and shows what the file says. False when the write was refused.
    /// </summary>
    public bool BringBack(RemovedRule removed)
    {
        return Accepted(removed.Rule.Id, _writes.BringBack(removed));
    }

    /// <summary>
    /// A rule was written to the file: its page is the one open. A new rule that was saved leaves the draft, and a search or a
    /// filter that would hide it is cleared.
    /// </summary>
    public void OpenSaved(string ruleId)
    {
        var savedDraft = Draft.HasId(ruleId);

        if(savedDraft)
        {
            Draft.Saved();
            ClearUnfinishedDraftBanner();
            Rebuild();
        }

        IsDraftOpen = false;

        var row = Team.RowOf(ruleId);

        if(row == null)
            return;

        if(savedDraft)
            ShowRuleSaved(ruleId);

        SelectedItem = row;
        IsPageOpen = IsOnePane;

        if(savedDraft && !IsOnePane && DraftSaved != null)
            DraftSaved(row);
    }

    private static int IndexOfRow(List<TeamRuleRowViewModel> rows, string ruleId)
    {
        for(var i = 0; i < rows.Count; i++)
        {
            if(rows[i].Id == ruleId)
                return i;
        }

        return -1;
    }

    private List<TeamRuleRowViewModel> TeamRows()
    {
        var rows = new List<TeamRuleRowViewModel>();

        foreach(var item in Items)
        {
            if(item is TeamRuleRowViewModel row)
                rows.Add(row);
        }

        return rows;
    }

    private void ReloadSettings()
    {
        Reload();
        FileRules.Reload();
    }

    private void OnFileRulesArrived()
    {
        if(FileRulesArrived != null)
            FileRulesArrived();
    }

    private void OnSetupChanged(object sender, PropertyChangedEventArgs e)
    {
        if(e.PropertyName == nameof(RulesSetupViewModel.NeedsSetup))
            OnPropertyChanged(nameof(ShowsNoRuleBlock));

        if(e.PropertyName == nameof(RulesSetupViewModel.IsStarting))
            SetupWritingChanged();
    }

    /// <summary>
    /// While the setup writes the settings file no page can be saved, and a new rule cannot be begun.
    /// </summary>
    private void SetupWritingChanged()
    {
        NewRuleFromHeadCommand.NotifyCanExecuteChanged();

        if(Draft.Page != null)
            Draft.Page.IsSetupWriting = Setup.IsStarting;

        Team.SetSetupWriting(Setup.IsStarting);
    }

    partial void OnSearchTextChanged(string value)
    {
        Rebuild();
    }

    partial void OnSelectedFilterChanged(FilterSegmentViewModel value)
    {
        Rebuild();
    }

    partial void OnSelectedItemChanged(RuleListItemViewModel value)
    {
        if(value != null)
            IsDraftOpen = value is DraftRuleRowViewModel;

        // another rule is opened: the strip of the rule that was sent here goes
        Opening.EndNarrowingWhenLeft();

        if(value is FileRuleRowViewModel fileRow)
            FileRules.ShowRule(fileRow);

        RefreshBeside();
    }

    partial void OnSelectedItemChanged(RuleListItemViewModel oldValue, RuleListItemViewModel newValue)
    {
        Opening.SelectionChanged(oldValue, newValue);
    }

    partial void OnIsOnePaneChanged(bool value)
    {
        RefreshBeside();

        if(!value)
            Opening.KeepOpen();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    private bool CanNewRuleFromHead()
    {
        return !Setup.IsStarting;
    }

    [RelayCommand(CanExecute = nameof(CanNewRuleFromHead))]
    private void NewRuleFromHead()
    {
        NewRule();
    }

    [RelayCommand]
    private void Back()
    {
        IsPageOpen = false;
    }

    [RelayCommand]
    private void OpenSettingsFile()
    {
        RequestOpenFile(_folder.SettingsPath);
    }

    /// <summary>
    /// Whether a write was accepted. A refusal is shown as the banner and the row and page of the rule show what the file says.
    /// </summary>
    private bool Accepted(string ruleId, string message)
    {
        if(message == null)
            return true;

        ShowBanner(message);
        Team.RefreshRow(ruleId);

        return false;
    }

    /// <summary>
    /// A new rule was saved: a search or a filter that would hide it is cleared. The rule is always among the rules read.
    /// </summary>
    private void ShowRuleSaved(string ruleId)
    {
        var definition = Team.DefinitionOf(ruleId);

        if(!RuleListFilter.MatchesSearch(definition, SearchText))
            SearchText = string.Empty;

        if(!RuleListFilter.Passes(SelectedFilter.Filter, definition))
            SelectedFilter = Filters[0];
    }

    private void ShowBanner(string text)
    {
        BannerText = text;
        CanOpenSettingsFile = _folder.SettingsExist || File.Exists(_folder.SettingsPath);
    }

    private void UpdateCounts()
    {
        foreach(var segment in Filters)
        {
            segment.Count = Team.CountPassing(segment.Filter) + FileRules.CountPassing(segment.Filter);
        }

        Team.UpdateHeading();
        FileRules.UpdateHeading();
    }

    private void UpdateNoMatch(IReadOnlyList<RuleListItemViewModel> desired)
    {
        var searching = SearchText.Trim().Length > 0;
        var anyRow = false;
        var anyFileRow = false;

        foreach(var item in desired)
        {
            if(item is TeamRuleRowViewModel || item is DraftRuleRowViewModel)
                anyRow = true;

            if(item is FileRuleRowViewModel)
                anyFileRow = true;
        }

        HasNoMatch = HasLoaded && !Setup.NeedsSetup && searching && !anyRow && !anyFileRow && Team.Heading.IsExpanded && FileRules.Heading.IsExpanded && FileRules.IsRead;

        if(HasNoMatch)
        {
            NoMatchText = $"No rule matches “{SearchText.Trim()}”";
        }
        else
        {
            NoMatchText = string.Empty;
        }
    }
}