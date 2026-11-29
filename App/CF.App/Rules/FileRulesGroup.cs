using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CF.App.Rules.Page;
using CF.App.Shell;
using CF.Core.Code;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.App.Rules;

/// <summary>
/// The second group of the list: the rules the repository's own .editorconfig sets. They are asked of the rule service, off the
/// interface's thread (the listing starts the SDK's tool to find the titles and takes about half a second), and the group
/// arrives when it is ready. They are listed with their effect as a fact: nothing here changes them. The group reads the
/// screen's own model for the search, the filter and the row that is chosen.
/// </summary>
internal sealed class FileRulesGroup : IDisposable
{
    private static string GroupName { get; } = ".editorconfig";

    private static string FileNote { get; } = "On and off are set in the file";

    private static string ReadingNote { get; } = "Reading .editorconfig";

    private readonly RulesViewModel _model;
    private readonly IRuleService _service;
    private readonly OpenedFolder _folder;
    private readonly ErrorReport _errors;
    private readonly ISettingsChangeSource _watcher;
    private readonly Dictionary<string, FileRuleRowViewModel> _rows = new Dictionary<string, FileRuleRowViewModel>(StringComparer.Ordinal);
    private List<FileRule> _rules = new List<FileRule>();
    private IReadOnlyList<string> _notes = new List<string>();
    private string _fileName;
    private string _problem;
    private Strictness _strictness = Strictness.Standard;
    private int _reading;

    public FileRulesGroup(RulesViewModel model, RulesParts parts)
    {
        _model = model;
        _service = parts.Rules;
        _folder = parts.Folder;
        _errors = parts.Errors;
        Heading = CreateHeading();
        Page = new FileRulePageViewModel(OpenEditorConfigLine);
        _watcher = parts.EditorConfigChanges;

        if(_watcher != null)
            _watcher.Changed += Reload;
    }

    /// <summary>
    /// Raised on the interface's thread each time the rules of .editorconfig have been listed and are in the list.
    /// </summary>
    public event Action Arrived;

    /// <summary>
    /// Raised when a person asks to open .editorconfig at a line.
    /// </summary>
    public event Action<string, int> OpenLineRequested;

    /// <summary>
    /// The heading of the group in the list.
    /// </summary>
    public GroupHeadingViewModel Heading { get; }

    /// <summary>
    /// The one page of the rules .editorconfig sets, bound to the rule that is chosen.
    /// </summary>
    public FileRulePageViewModel Page { get; }

    /// <summary>
    /// Whether the group has been read (or has said why it could not be): it is still being read before that.
    /// </summary>
    public bool IsRead { get; private set; }

    /// <summary>
    /// How many rules .editorconfig sets.
    /// </summary>
    public int RuleCount
    {
        get
        {
            return _rules.Count;
        }
    }

    /// <summary>
    /// Asks for the rules of .editorconfig again, off the interface's thread, and shows them when they arrive. The rows
    /// shown stay until then.
    /// </summary>
    public void Reload()
    {
        _reading++;

        var delivery = new FileRulesDelivery(this, _reading);

        Task.Run(ReadRules).ContinueWith(delivery.Deliver, TaskScheduler.Default);
    }

    /// <summary>
    /// Takes in what a reading found, unless a newer reading was asked for meanwhile.
    /// </summary>
    public void Show(int generation, FileRulesAnswer answer)
    {
        if(generation != _reading)
            return;

        _problem = answer.Problem;
        _strictness = ReadStrictness();
        _fileName = FirstFileName(answer.Listings);
        _rules = RulesOf(answer.Listings);
        _notes = NotesOf(answer.Listings);
        IsRead = true;
        UpdateRows();
        _model.Rebuild();

        if(Arrived != null)
            Arrived();
    }

    /// <summary>
    /// Whether a row is of a rule the group still holds.
    /// </summary>
    public bool Holds(FileRuleRowViewModel row)
    {
        return _rows.ContainsKey(row.Rule.Id);
    }

    /// <summary>
    /// Shows the rule of a row on the page.
    /// </summary>
    public void ShowRule(FileRuleRowViewModel row)
    {
        Page.Show(row.Rule, _strictness);
    }

    /// <summary>
    /// The number of rules of .editorconfig that pass one choice of the filter.
    /// </summary>
    public int CountPassing(RuleFilter filter)
    {
        var count = 0;

        foreach(var rule in _rules)
        {
            if(Passes(filter, rule))
                count++;
        }

        return count;
    }

    /// <summary>
    /// Sets what the heading says from what has been read.
    /// </summary>
    public void UpdateHeading()
    {
        var hasFile = IsRead && _problem == null && _fileName != null;

        Heading.ShowsCount = hasFile;
        Heading.TotalCount = _rules.Count;
        Heading.IsFiltered = _model.IsListFiltered;
        Heading.HasOpenFile = hasFile;
        Heading.NoteHasLock = IsRead;
        Heading.Note = IsRead ? FileNote : ReadingNote;
    }

    /// <summary>
    /// The heading and, while it is open, what is under it: the problem, the notes and the rules that pass the filter and the search.
    /// </summary>
    public IEnumerable<RuleListItemViewModel> CreateItems()
    {
        var filter = _model.SelectedFilter.Filter;
        var shown = RulesShown(filter);

        Heading.Count = shown.Count;
        yield return Heading;

        if(!Heading.IsExpanded || !IsRead)
            yield break;

        if(_problem != null)
        {
            yield return new GroupNoteViewModel(_problem, false);
            yield break;
        }

        if(_fileName == null)
        {
            yield return new GroupNoteViewModel($"No {GroupName} in {_folder.Name}.", false);
            yield break;
        }

        foreach(var note in _notes)
        {
            yield return new GroupNoteViewModel(note, true);
        }

        if(shown.Count == 0 && _model.SearchText.Trim().Length == 0)
            yield return new GroupNoteViewModel(EmptyGroupText(filter), _rules.Count > 0);

        foreach(var rule in shown)
        {
            var row = _rows[rule.Id];

            row.ApplyFilter(filter);
            yield return row;
        }
    }

    /// <summary>
    /// Stops watching .editorconfig.
    /// </summary>
    public void Dispose()
    {
        if(_watcher == null)
            return;

        _watcher.Changed -= Reload;
        _watcher.Dispose();
    }

    private static string FirstFileName(IReadOnlyList<FileRuleListing> listings)
    {
        if(listings == null)
            return null;

        foreach(var listing in listings)
        {
            if(listing.File != null)
                return listing.File;
        }

        return null;
    }

    private static List<FileRule> RulesOf(IReadOnlyList<FileRuleListing> listings)
    {
        var rules = new List<FileRule>();

        if(listings == null)
            return rules;

        foreach(var listing in listings)
        {
            rules.AddRange(listing.Rules);
        }

        return rules;
    }

    private static List<string> NotesOf(IReadOnlyList<FileRuleListing> listings)
    {
        var notes = new List<string>();

        if(listings == null)
            return notes;

        foreach(var listing in listings)
        {
            notes.AddRange(listing.Notes);
        }

        return notes;
    }

    // The filter has the four choices that are handled here and nothing else reaches this method.
    private static bool Passes(RuleFilter filter, FileRule rule)
    {
        if(filter == RuleFilter.All)
            return true;

        foreach(var place in rule.Places)
        {
            if(FileRuleRowViewModel.MatchesEffect(place, filter))
                return true;
        }

        return false;
    }

    private string EmptyGroupText(RuleFilter filter)
    {
        if(_rules.Count == 0)
            return $"No rules set in {GroupName}.";

        switch(filter)
        {
            case RuleFilter.All:
                return $"No rules set in {GroupName}.";
            case RuleFilter.Blocks:
                return $"No {GroupName} rule blocks.";
            case RuleFilter.Warns:
                return $"No {GroupName} rule warns.";
            case RuleFilter.Off:
                return $"No {GroupName} rule is off.";
            default:
                throw new ArgumentOutOfRangeException(nameof(filter));
        }
    }

    private FileRulesAnswer ReadRules()
    {
        try
        {
            return new FileRulesAnswer(_service.ListFileRules(_folder.SettingsPath), null);
        }
        catch(RuleChangeException exception)
        {
            return new FileRulesAnswer(null, exception.Message);
        }
        catch(SettingsException exception)
        {
            return new FileRulesAnswer(null, SettingsFileName.FormatError(_folder.SettingsPath, exception));
        }
        catch(Exception exception)
        {
            return new FileRulesAnswer(null, _errors.Record(exception, "The rules of .editorconfig could not be listed."));
        }
    }

    /// <summary>
    /// The strictness in force, which the settings file chooses; standard when there is no file or it cannot be read.
    /// </summary>
    private Strictness ReadStrictness()
    {
        try
        {
            return _service.ReadSettings(_folder.SettingsPath).Strictness;
        }
        catch(SettingsException)
        {
            return Strictness.Standard;
        }
    }

    private void UpdateRows()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach(var rule in _rules)
        {
            ids.Add(rule.Id);
        }

        RemoveStaleRows(ids);

        foreach(var rule in _rules)
        {
            if(_rows.TryGetValue(rule.Id, out var existing))
            {
                existing.Update(rule);
                continue;
            }

            AddRow(rule);
        }

        if(_model.SelectedItem is FileRuleRowViewModel selected && _rows.TryGetValue(selected.Id, out var current))
            Page.Show(current.Rule, _strictness);
    }

    private void RemoveStaleRows(HashSet<string> ids)
    {
        var stale = new List<string>();

        foreach(var id in _rows.Keys)
        {
            if(!ids.Contains(id))
                stale.Add(id);
        }

        foreach(var id in stale)
        {
            _rows.Remove(id);
        }
    }

    private void AddRow(FileRule rule)
    {
        var row = new FileRuleRowViewModel(rule, OpenEditorConfigLine);
        var opening = new FileRowOpening(_model, row);

        row.OpenPageRequested += opening.Open;
        _rows[rule.Id] = row;
    }

    private List<FileRule> RulesShown(RuleFilter filter)
    {
        var shown = new List<FileRule>();

        foreach(var rule in _rules)
        {
            if(Passes(filter, rule) && MatchesSearch(rule))
                shown.Add(rule);
        }

        return shown;
    }

    private bool MatchesSearch(FileRule rule)
    {
        var text = _model.SearchText.Trim();

        if(text.Length == 0)
            return true;

        if(rule.Id.Contains(text, StringComparison.OrdinalIgnoreCase))
            return true;

        return rule.Title != null && rule.Title.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private GroupHeadingViewModel CreateHeading()
    {
        var parts = new GroupHeadingParts
        {
            Source = GroupSource.EditorConfig,
            Name = GroupName,
            Note = ReadingNote,
            SpokenSource = "on and off set in the file",
            Changed = _model.Rebuild,
            OpenFile = OpenEditorConfig
        };

        return new GroupHeadingViewModel(parts)
        {
            ShowsCount = false
        };
    }

    private string EditorConfigPath()
    {
        var folder = Path.GetDirectoryName(_folder.SettingsPath);
        var name = _fileName;

        if(folder == null)
            folder = string.Empty;

        if(name == null)
            name = GroupName;

        return Path.Combine(folder, name);
    }

    private void OpenEditorConfig()
    {
        _model.RequestOpenFile(EditorConfigPath());
    }

    private void OpenEditorConfigLine(int line)
    {
        if(OpenLineRequested != null)
            OpenLineRequested(EditorConfigPath(), line);
    }
}