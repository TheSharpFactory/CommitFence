using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules.Page;

/// <summary>
/// The page of one team rule, or of a new one that is not saved yet: its title and its sentence, which are edited and wait
/// for "Save rule"; its switch and its effect, which are saved at once. It is made once for a rule and kept while the app
/// runs, so choosing another rule shows another page and never builds one again, and a rule's unsaved edits are still there
/// when it is chosen again. What the head says about saving, and where a refusal is said, are parts of their own.
/// </summary>
internal sealed partial class RulePageViewModel : ObservableObject
{
    private readonly RuleCatalog _catalog;
    private readonly IRuleChanges _changes;
    private readonly RuleTryFeed _tryFeed;
    private bool _loading;
    private bool _justSaved;
    private bool _syncingEffect;
    private RuleSignature _baselineSignature;
    private RuleDefinition _baseline;
    private string _copyOf;
    private string _id;

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Why { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [ObservableProperty]
    public partial Severity Severity { get; set; }

    [ObservableProperty]
    public partial EffectMenuEntry SelectedEffect { get; set; }

    [ObservableProperty]
    public partial string ArtifactName { get; set; }

    [ObservableProperty]
    public partial string LanguageId { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsForbid { get; set; }

    [ObservableProperty]
    public partial bool IsDirty { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSetupWriting { get; set; }

    [ObservableProperty]
    public partial string ErrorText { get; set; }

    [ObservableProperty]
    public partial bool IsMoreOpen { get; set; }

    /// <summary>
    /// Where the rule was sent from to be narrowed, while it is: the strip above its sentence.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOrigin), nameof(OriginText))]
    public partial NarrowOrigin Origin { get; set; }

    public RulePageViewModel(RuleCatalog catalog, IRuleChanges changes, string id, RuleDefinition rule)
    {
        _catalog = catalog;
        _changes = changes;
        _id = id;
        IsDraft = rule == null;
        Flows = new RuleClauseFlows(this);
        Head = new RulePageHeadViewModel(this, changes);
        Reasons = new RulePageReasonsViewModel(this);
        Words = new RuleTokenWordsViewModel(this);
        Edits = new RuleSentenceEdits(this);
        _tryFeed = new RuleTryFeed(this, changes);
        Effects = new List<EffectMenuEntry> { new EffectMenuEntry(Severity.Block), new EffectMenuEntry(Severity.Warn) };
        ArtifactPicker = new PickerViewModel("The rule is for", 340, "Find an artifact", "No artifact matches.");
        ArtifactPicker.Chosen += OnArtifactChosen;
        LanguagePicker = new PickerViewModel("Language", 200, "Find a language", "No language matches.");
        LanguagePicker.Chosen += OnLanguageChosen;
        KindPicker = new PickerViewModel("Require or forbid", 340, "Find", "Nothing matches.");
        KindPicker.Chosen += OnKindChosen;

        if(rule == null)
        {
            StartDraft();
        }
        else
        {
            Update(rule);
        }
    }

    /// <summary>
    /// Raised when the page gains or loses unsaved edits, so that the row in the list can say so.
    /// </summary>
    public event Action DirtyChanged;

    /// <summary>
    /// Raised when the person asks to rename the rule (F2 or the Rename button): the view puts the keyboard in the title.
    /// </summary>
    public event Action RenameRequested;

    /// <summary>
    /// What the head says about saving: the id, what is unsaved, what keeps Save from working and the line under the title.
    /// </summary>
    public RulePageHeadViewModel Head { get; }

    /// <summary>
    /// Where a refusal is said, and the part of the sentence that is at fault.
    /// </summary>
    public RulePageReasonsViewModel Reasons { get; }

    /// <summary>
    /// The clauses of the sentence as flows of tokens.
    /// </summary>
    public RuleClauseFlows Flows { get; }

    /// <summary>
    /// What a person does to the sentence: adds a condition, a requirement or a path, and takes one away.
    /// </summary>
    public RuleSentenceEdits Edits { get; }

    /// <summary>
    /// The words of the head and of the sentence's first tokens.
    /// </summary>
    public RuleTokenWordsViewModel Words { get; }

    /// <summary>
    /// Try it: the code of this page and what the rule, as the page holds it now, says about the code.
    /// </summary>
    public TryItViewModel TryIt { get; } = new TryItViewModel();

    public bool IsDraft { get; }

    /// <summary>
    /// The two entries of the choice "When code breaks it".
    /// </summary>
    public IReadOnlyList<EffectMenuEntry> Effects { get; }

    /// <summary>
    /// The where clause: its conditions, then the add button, as one flow.
    /// </summary>
    public ObservableCollection<object> WhereFlow { get; } = new ObservableCollection<object>();

    /// <summary>
    /// The conditions of the require clause. A rule that forbids has none.
    /// </summary>
    public ObservableCollection<ConditionViewModel> RequireFlow { get; } = new ObservableCollection<ConditionViewModel>();

    /// <summary>
    /// The require clause as one flow: its conditions, then the add button.
    /// </summary>
    public ObservableCollection<object> RequireItems { get; } = new ObservableCollection<object>();

    /// <summary>
    /// The within clause as one flow: the paths, then the add button; or the words "every file" and the add button.
    /// </summary>
    public ObservableCollection<object> WithinFlow { get; } = new ObservableCollection<object>();

    public PickerViewModel ArtifactPicker { get; }

    public PickerViewModel LanguagePicker { get; }

    public PickerViewModel KindPicker { get; }

    public bool HasOrigin
    {
        get
        {
            return Origin != null;
        }
    }

    public string OriginText
    {
        get
        {
            if(Origin == null)
                return string.Empty;

            return Origin.Text;
        }
    }

    public bool HasTitle
    {
        get
        {
            return Title.Trim().Length > 0;
        }
    }

    public string DraftSpokenName
    {
        get
        {
            var id = "no ID";
            var title = "Name the rule";

            if(HasId)
                id = Id;

            if(HasTitle)
                title = Title;

            return $"New rule, not saved yet: {id}, {title}.";
        }
    }

    public string Id
    {
        get
        {
            return _id;
        }

        set
        {
            if(!IsDraft || !SetProperty(ref _id, value))
                return;

            OnPropertyChanged(nameof(HasId));
            OnPropertyChanged(nameof(DraftSpokenName));
            EditMade();
        }
    }

    public bool HasId
    {
        get
        {
            return Id.Length > 0;
        }
    }

    public bool IsSaved
    {
        get
        {
            return !IsDraft;
        }
    }

    /// <summary>
    /// The name of the repository, as the words of the path picker say it.
    /// </summary>
    public string RepositoryName
    {
        get
        {
            return _changes.RepositoryName;
        }
    }

    /// <summary>
    /// What the message field shows while it is empty: that a finding then says the title, and the title.
    /// </summary>
    public string MessagePlaceholder
    {
        get
        {
            if(Title.Trim().Length == 0)
                return "Name the rule";

            return $"Uses the title: {Title.Trim()}";
        }
    }

    /// <summary>
    /// The paths of the within clause, in their order.
    /// </summary>
    public IReadOnlyList<PathPieceViewModel> Paths
    {
        get
        {
            var paths = new List<PathPieceViewModel>();

            foreach(var item in WithinFlow)
            {
                if(item is PathPieceViewModel path)
                    paths.Add(path);
            }

            return paths;
        }
    }

    /// <summary>
    /// The patterns the rule applies to, as the page holds them: a path that has no pattern yet is not one.
    /// </summary>
    public IReadOnlyList<string> PathPatterns
    {
        get
        {
            var patterns = new List<string>();

            foreach(var path in Paths)
            {
                if(!path.IsNew)
                    patterns.Add(path.Pattern);
            }

            return patterns;
        }
    }

    public bool IsRequire
    {
        get
        {
            return !IsForbid;
        }
    }

    public string ArtifactWords
    {
        get
        {
            return SentenceWords.Artifact(ArtifactName);
        }
    }

    public bool ArtifactIsEmpty
    {
        get
        {
            return ArtifactName == null;
        }
    }

    public string LanguageText
    {
        get
        {
            return _catalog.LanguageName(LanguageId);
        }
    }

    public bool HasError
    {
        get
        {
            return ErrorText != null;
        }
    }

    public bool NoCondition
    {
        get
        {
            return WhereConditions().Count == 0;
        }
    }

    /// <summary>
    /// Whether the sentence holds everything a rule needs: a title, an artifact type, and a property and a value in every
    /// condition, and, when the rule requires, at least one condition after "require".
    /// </summary>
    public bool IsComplete
    {
        get
        {
            if(Title.Trim().Length == 0 || _catalog.FindArtifact(LanguageId, ArtifactName) == null)
                return false;

            if(!RuleClauseFlows.AllComplete(WhereConditions()) || Reasons.HasInvalidCondition)
                return false;

            return IsForbid || (RequireFlow.Count > 0 && RuleClauseFlows.AllComplete(RequireFlow));
        }
    }

    public bool CanSave
    {
        get
        {
            return Head.SaveBlocker == null && Head.IsUnsaved;
        }
    }

    /// <summary>
    /// What Save's tip says while it is off: what to do. The reason itself is the line under the title and Save's description.
    /// </summary>
    public string SaveTip
    {
        get
        {
            if(Head.HasLocalRefusal)
                return null;

            if(Reasons.InvalidReason != null)
                return "Fix the sentence to save it.";

            if(Title.Trim().Length == 0)
                return "Name the rule to save it";

            if(IsComplete)
                return null;

            return "Finish the sentence to save it";
        }
    }

    /// <summary>
    /// The conditions of the where clause, in their order.
    /// </summary>
    public List<ConditionViewModel> WhereConditions()
    {
        var conditions = new List<ConditionViewModel>();

        foreach(var item in WhereFlow)
        {
            if(item is ConditionViewModel condition)
                conditions.Add(condition);
        }

        return conditions;
    }

    /// <summary>
    /// The conditions of the where clause, then the requirements of the require clause.
    /// </summary>
    public List<ConditionViewModel> AllConditions()
    {
        var conditions = WhereConditions();

        conditions.AddRange(RequireFlow);

        return conditions;
    }

    public PathMatches FindPathFiles(string pattern)
    {
        return _changes.FindPathFiles(LanguageId, pattern);
    }

    public IEnumerable<PropertyDescriptor> PropertiesOffered()
    {
        var artifact = _catalog.FindArtifact(LanguageId, ArtifactName);

        if(artifact == null)
            return new List<PropertyDescriptor>();

        return artifact.Properties;
    }

    public PropertyDescriptor FindProperty(string propertyName)
    {
        return _catalog.FindProperty(LanguageId, ArtifactName, propertyName);
    }

    /// <summary>
    /// A picker of a path was opened, typed in or closed: the head says "Unsaved" as soon as there is a draft.
    /// </summary>
    public void DraftChanged()
    {
        RefreshHead();
    }

    /// <summary>
    /// Takes in what the settings file says now. The switch and the effect always follow the file. The title and the sentence
    /// follow it too, unless the person has edits that are not saved: those stay, and are compared with the new file.
    /// </summary>
    public void Update(RuleDefinition rule)
    {
        _baseline = rule;
        TryIt.PathsChanged(rule.Paths);
        SetEffectFrom(rule.Enabled, rule.Severity);

        var signature = RuleSignature.Of(rule);

        if(_justSaved || (!IsDirty && !signature.Equals(_baselineSignature)) || WhereFlow.Count == 0)
        {
            _justSaved = false;
            LoadEdits(rule);
            return;
        }

        _baselineSignature = signature;
        EditMade();
    }

    /// <summary>
    /// A change of the sentence or the title was made.
    /// </summary>
    public void EditMade()
    {
        if(_loading)
            return;

        ErrorText = null;

        var dirty = IsDraft || !RuleOfPage.Signature(this).Equals(_baselineSignature);
        var changed = dirty != IsDirty;

        IsDirty = dirty;
        RefreshState();

        if(changed && DirtyChanged != null)
            DirtyChanged();
    }

    /// <summary>
    /// The rule is sent here from another screen to be narrowed: the strip says where from, and a new empty condition is added to its
    /// where clause with its property picker open. Nothing is saved until "Save rule".
    /// </summary>
    public void BeginNarrowing(NarrowOrigin origin)
    {
        Origin = origin;
        Edits.AddCondition();
    }

    /// <summary>
    /// Opens the picker of the artifact type. A new rule opens with it open: its first token is empty.
    /// </summary>
    public void OpenArtifactPicker(bool byKeyboard)
    {
        ArtifactPicker.Open(RulePickerEntries.Artifacts(_catalog, LanguageId, ArtifactName), byKeyboard);
    }

    public void OpenLanguagePicker(bool byKeyboard)
    {
        LanguagePicker.Open(RulePickerEntries.Languages(_catalog, LanguageId, IsDraft), byKeyboard);
    }

    public void OpenKindPicker(bool byKeyboard)
    {
        KindPicker.Open(RulePickerEntries.Kinds(IsForbid), byKeyboard);
    }

    /// <summary>
    /// Tells the bindings to read the switch and the effect again: a change was refused and they must show the file's.
    /// </summary>
    public void RefreshBindings()
    {
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(SelectedEffect));
    }

    /// <summary>
    /// Makes this new rule a copy of a rule: the same sentence and effect, the title "Copy of" and the rule's title. It stays
    /// unsaved, and saving it puts it right after the rule it copies.
    /// </summary>
    public void FillFrom(RuleDefinition source)
    {
        _loading = true;
        Title = $"Copy of {source.Title}";
        LanguageId = source.Language;
        ArtifactName = source.ArtifactType;
        IsForbid = source.Forbid;
        SetEffectFrom(source.Enabled, source.Severity);
        FillWords(source);
        _loading = false;
        _copyOf = source.Id;
        RefreshPositions();
        IsDirty = true;
        RefreshState();
    }

    partial void OnTitleChanged(string value)
    {
        OnPropertyChanged(nameof(HasTitle));
        OnPropertyChanged(nameof(DraftSpokenName));
        Words.Refresh();
        OnPropertyChanged(nameof(MessagePlaceholder));
        EditMade();
    }

    partial void OnMessageChanged(string value)
    {
        EditMade();
    }

    partial void OnWhyChanged(string value)
    {
        EditMade();
    }

    partial void OnIsOnChanged(bool value)
    {
        Words.Refresh();
    }

    partial void OnIsForbidChanged(bool value)
    {
        OnPropertyChanged(nameof(IsRequire));
        Words.Refresh();
    }

    partial void OnArtifactNameChanged(string value)
    {
        OnPropertyChanged(nameof(ArtifactWords));
        OnPropertyChanged(nameof(ArtifactIsEmpty));
        Words.Refresh();
    }

    partial void OnLanguageIdChanged(string value)
    {
        OnPropertyChanged(nameof(LanguageText));
        Words.Refresh();
    }

    partial void OnSelectedEffectChanged(EffectMenuEntry value)
    {
        if(_syncingEffect || value == null || value.Severity == Severity)
            return;

        if(IsDraft)
        {
            SetEffectFrom(IsOn, value.Severity);
        }
        else
        {
            _changes.SetSeverity(Id, value.Severity);
        }
    }

    partial void OnIsDirtyChanged(bool value)
    {
        RefreshHead();
    }

    partial void OnIsSetupWritingChanged(bool value)
    {
        RefreshHead();
    }

    [RelayCommand]
    private void BackToOrigin()
    {
        foreach(var condition in WhereConditions())
        {
            condition.PropertyPicker.Close();
            condition.ComparisonPicker.Close();
        }

        if(Origin != null)
            Origin.Back();
    }

    [RelayCommand]
    private void ToggleSwitch()
    {
        _changes.SetEnabled(Id, !IsOn);
    }

    [RelayCommand]
    private void Rename()
    {
        if(RenameRequested != null)
            RenameRequested();
    }

    [RelayCommand]
    private void OpenArtifact()
    {
        OpenArtifactPicker(false);
    }

    [RelayCommand]
    private void OpenLanguage()
    {
        OpenLanguagePicker(false);
    }

    [RelayCommand]
    private void OpenKind()
    {
        OpenKindPicker(false);
    }

    [RelayCommand]
    private void OpenMore()
    {
        IsMoreOpen = true;
    }

    [RelayCommand]
    private void DuplicateRule()
    {
        IsMoreOpen = false;
        _changes.DuplicateRule(Id);
    }

    [RelayCommand]
    private void RemoveRule()
    {
        IsMoreOpen = false;
        _changes.RemoveRule(Id);
    }

    [RelayCommand]
    private void Discard()
    {
        if(_baseline == null)
        {
            _changes.DiscardDraft();
            return;
        }

        Head.CancelOpenPickers();

        if(IsDirty)
        {
            LoadEdits(_baseline);
        }
        else
        {
            RefreshHead();
        }
    }

    [RelayCommand]
    private void AttemptSave()
    {
        if(!Head.IsUnsaved)
            return;

        if(CanSave)
        {
            Save();
        }
        else
        {
            Head.GoToBlocker();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if(!Head.CommitOpenDrafts() || !CanSave)
        {
            Head.GoToBlocker();
            return;
        }

        _justSaved = true;

        var message = (string)null;

        if(_baseline == null)
        {
            message = _changes.AddRule(RuleOfPage.Draft(this), _copyOf);
        }
        else
        {
            message = _changes.ChangeRule(Id, RuleOfPage.Change(this));
        }

        if(message == null)
            return;

        _justSaved = false;

        if(Head.HasIdProblem)
        {
            RefreshHead();
            Head.RequestFocus(this);
        }
        else
        {
            ErrorText = message;
            OnPropertyChanged(nameof(HasError));
        }
    }

    private void StartDraft()
    {
        LanguageId = _catalog.DefaultLanguageId;
        IsOn = true;
        SetEffectFrom(true, Severity.Block);
        _loading = true;
        Flows.Start();
        _loading = false;
        RefreshPositions();
        IsDirty = true;
        RefreshState();
    }

    private void LoadEdits(RuleDefinition rule)
    {
        _loading = true;
        Title = rule.Title;
        LanguageId = rule.Language;
        ArtifactName = rule.ArtifactType;
        IsForbid = rule.Forbid;
        FillWords(rule);
        _loading = false;
        _baselineSignature = RuleOfPage.Signature(this);
        RefreshPositions();
        Origin = null;

        var changed = IsDirty;

        IsDirty = false;
        ErrorText = null;
        RefreshState();

        if(changed && DirtyChanged != null)
            DirtyChanged();
    }

    /// <summary>
    /// Fills the clauses, the paths, the message and the reason from a rule.
    /// </summary>
    private void FillWords(RuleDefinition rule)
    {
        Flows.Fill(rule);
        Message = TextOrEmpty.Of(rule.Message);
        Why = TextOrEmpty.Of(rule.Why);
    }

    private void SetEffectFrom(bool enabled, Severity severity)
    {
        _syncingEffect = true;
        IsOn = enabled;
        Severity = severity;

        foreach(var entry in Effects)
        {
            entry.IsCurrent = entry.Severity == severity;
        }

        SelectedEffect = EffectOf(severity);
        _syncingEffect = false;
    }

    /// <summary>
    /// The entry of the choice for an effect. Both effects are in it, so there is always one.
    /// </summary>
    private EffectMenuEntry EffectOf(Severity severity)
    {
        foreach(var entry in Effects)
        {
            if(entry.Severity == severity)
                return entry;
        }

        return null;
    }

    public void RefreshPositions()
    {
        Flows.RefreshPositions();
        OnPropertyChanged(nameof(PathPatterns));
        OnPropertyChanged(nameof(NoCondition));
    }

    /// <summary>
    /// Puts the within clause in order: the words "every file" while there is no path, the paths each followed by "or" but the last,
    /// then the add button.
    /// </summary>
    public void RefreshPaths()
    {
        Flows.RefreshPaths();
        OnPropertyChanged(nameof(PathPatterns));
    }

    /// <summary>
    /// The head and the reasons read again what the page holds, and Save is on or off as they say.
    /// </summary>
    private void RefreshHead()
    {
        Head.Refresh();
        Reasons.Refresh();
        OnPropertyChanged(nameof(SaveTip));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
    }

    private void RefreshState()
    {
        foreach(var condition in AllConditions())
        {
            condition.RefreshWords();
        }

        foreach(var path in Paths)
        {
            path.RefreshWords();
        }

        Flows.MarkConflicts();
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(SaveTip));
        SaveCommand.NotifyCanExecuteChanged();
        RefreshHead();
        OnPropertyChanged(nameof(HasError));
        Reasons.RefreshInvalid();
        Reasons.Refresh();
        TryIt.PathsChanged(PathPatterns);
        TryIt.RuleChanged(Id, RepositoryName);
        TryIt.IsSaved = !IsDraft && !IsDirty;
        _tryFeed.Send(_baseline == null);
    }

    private void OnArtifactChosen(PickerEntryViewModel entry)
    {
        ArtifactName = entry.Key;
        EditMade();
    }

    private void OnLanguageChosen(PickerEntryViewModel entry)
    {
        if(entry.Key == LanguageId)
            return;

        LanguageId = entry.Key;
        ArtifactName = null;
        EditMade();
    }

    private void OnKindChosen(PickerEntryViewModel entry)
    {
        var forbid = entry.Key == RulePickerEntries.ForbidKey;

        if(forbid == IsForbid)
            return;

        IsForbid = forbid;

        if(forbid)
        {
            Flows.StashRequire();
        }
        else
        {
            Flows.RestoreRequire();
        }

        RefreshPositions();
        EditMade();

        if(!forbid && RequireFlow.Count == 1 && RequireFlow[0].IsEmpty)
            new ConditionPickerOpening(RequireFlow[0]).Post();
    }
}