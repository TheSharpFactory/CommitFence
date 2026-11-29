using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CF.App.Shell;
using CF.Core.Code;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.App.Rules;

/// <summary>
/// The second group of the list: the rules the repository's own .editorconfig sets. They are asked of the rule service, off the
/// interface's thread (the listing starts the SDK's tool to find the titles and takes about half a second), and the group
/// arrives when it is ready. They are listed with their effect as a fact: nothing here changes them.
/// </summary>
internal sealed partial class RulesViewModel
{
    private sealed record FileAnswer(IReadOnlyList<FileRuleListing> Listings, string Problem);

    /// <summary>
    /// Whether the group of .editorconfig has been read (or has said why it could not be): it is still being read before that.
    /// </summary>
    public bool FileRulesAreRead { get; private set; }

    /// <summary>
    /// Raised on the interface's thread each time the rules of .editorconfig have been listed and are in the list.
    /// </summary>
    public event Action FileRulesArrived;

    /// <summary>
    /// Asks for the rules of .editorconfig again, off the interface's thread, and shows them when they arrive. The rows
    /// shown stay until then.
    /// </summary>
    public void ReloadFileRules()
    {
        var generation = ++_fileReading;

        Task.Run(ReadFileRules).ContinueWith(task => Dispatcher.UIThread.Post(() => ShowFileRules(generation, task.Result)), TaskScheduler.Default);
    }

    private FileAnswer ReadFileRules()
    {
        try
        {
            return new FileAnswer(_rules.ListFileRules(_folder.SettingsPath), null);
        }
        catch(RuleChangeException exception)
        {
            return new FileAnswer(null, exception.Message);
        }
        catch(SettingsException exception)
        {
            return new FileAnswer(null, SettingsFileName.FormatError(_folder.SettingsPath, exception));
        }
        catch(Exception exception)
        {
            return new FileAnswer(null, UnexpectedErrors.Report.Record(exception, "The rules of .editorconfig could not be listed."));
        }
    }

    /// <summary>
    /// The strictness in force, which the settings file chooses; standard when there is no file or it cannot be read.
    /// </summary>
    private Strictness ReadStrictness()
    {
        try
        {
            return _rules.ReadSettings(_folder.SettingsPath).Strictness;
        }
        catch(SettingsException)
        {
            return Strictness.Standard;
        }
    }

    private void ShowFileRules(int generation, FileAnswer answer)
    {
        if(generation != _fileReading)
            return;

        _fileProblem = answer.Problem;
        _fileStrictness = ReadStrictness();
        _fileName = answer.Listings?.Select(listing => listing.File).FirstOrDefault(file => file != null);
        _fileRules = answer.Listings == null ? new List<FileRule>() : answer.Listings.SelectMany(listing => listing.Rules).ToList();
        _fileNotes = answer.Listings == null ? new List<string>() : answer.Listings.SelectMany(listing => listing.Notes).ToList();
        FileRulesAreRead = true;
        UpdateFileRows();
        Rebuild();
        FileRulesArrived?.Invoke();
    }

    private void UpdateFileRows()
    {
        var ids = new HashSet<string>(_fileRules.Select(rule => rule.Id), comparer: StringComparer.Ordinal);

        foreach(var stale in _fileRows.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _fileRows.Remove(stale);
        }

        foreach(var rule in _fileRules)
        {
            if(_fileRows.TryGetValue(rule.Id, out var row))
            {
                row.Update(rule);
                continue;
            }

            row = new FileRuleRowViewModel(rule, OpenEditorConfigLine);
            row.OpenPageRequested += () =>
            {
                SelectedItem = row;
                OpenSelectedRule();
            };
            _fileRows[rule.Id] = row;
        }

        if(SelectedItem is FileRuleRowViewModel selected && _fileRows.TryGetValue(selected.Id, out var current))
            FilePage.Show(current.Rule, _fileStrictness);
    }

    private void OpenEditorConfigLine(int line)
    {
        var folder = Path.GetDirectoryName(_folder.SettingsPath) ?? string.Empty;

        OpenLineRequested?.Invoke(Path.Combine(folder, _fileName ?? _fileGroupName), line);
    }

    public event Action<string, int> OpenLineRequested;

    private void OpenEditorConfig()
    {
        var folder = Path.GetDirectoryName(_folder.SettingsPath) ?? string.Empty;

        OpenFileRequested?.Invoke(Path.Combine(folder, _fileName ?? _fileGroupName));
    }

    private void UpdateFileHeading()
    {
        var hasFile = FileRulesAreRead && _fileProblem == null && _fileName != null;

        _fileHeading.ShowsCount = hasFile;
        _fileHeading.TotalCount = _fileRules.Count;
        _fileHeading.IsFiltered = IsListFiltered;
        _fileHeading.HasOpenFile = hasFile;
        _fileHeading.NoteHasLock = FileRulesAreRead;
        _fileHeading.Note = FileRulesAreRead ? FileNote : ReadingNote;
    }

    private IEnumerable<RuleListItemViewModel> CreateFileGroupItems()
    {
        var shown = _fileRules.Where(rule => PassesFile(SelectedFilter.Filter, rule) && MatchesFileSearch(rule)).ToList();

        _fileHeading.Count = shown.Count;
        yield return _fileHeading;
        if(!_fileHeading.IsExpanded || !FileRulesAreRead)
            yield break;

        if(_fileProblem != null)
        {
            yield return new GroupNoteViewModel(_fileProblem, false);
            yield break;
        }

        if(_fileName == null)
        {
            yield return new GroupNoteViewModel($"No {_fileGroupName} in {_folder.Name}.", false);
            yield break;
        }

        foreach(var note in _fileNotes)
        {
            yield return new GroupNoteViewModel(note, true);
        }

        if(shown.Count == 0 && SearchText.Trim().Length == 0)
            yield return new GroupNoteViewModel(EmptyFileGroupText(), _fileRules.Count > 0);

        foreach(var rule in shown)
        {
            var row = _fileRows[rule.Id];

            row.ApplyFilter(SelectedFilter.Filter);
            yield return row;
        }
    }

    private static bool PassesFile(RuleFilter filter, FileRule rule)
    {
        return filter switch
        {
            RuleFilter.All => true,
            RuleFilter.Blocks or RuleFilter.Warns or RuleFilter.Off => rule.Places.Any(place => FileRuleRowViewModel.MatchesEffect(place, filter)),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null)
        };
    }

    private bool MatchesFileSearch(FileRule rule)
    {
        var text = SearchText.Trim();

        if(text.Length == 0)
            return true;

        return rule.Id.Contains(text, StringComparison.OrdinalIgnoreCase) || (rule.Title?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private string EmptyFileGroupText()
    {
        if(_fileRules.Count == 0)
            return $"No rules set in {_fileGroupName}.";

        return SelectedFilter.Filter switch
        {
            RuleFilter.All => $"No rules set in {_fileGroupName}.",
            RuleFilter.Blocks => $"No {_fileGroupName} rule blocks.",
            RuleFilter.Warns => $"No {_fileGroupName} rule warns.",
            RuleFilter.Off => $"No {_fileGroupName} rule is off.",
            _ => throw new ArgumentOutOfRangeException(nameof(SelectedFilter))
        };
    }
}