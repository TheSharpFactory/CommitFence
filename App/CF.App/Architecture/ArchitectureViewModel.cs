using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Threading;
using CF.App.Rules;
using CF.App.Shell;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Architecture;

/// <summary>The structure service's report and the edits available for the chosen module.</summary>
internal sealed partial class ArchitectureViewModel : ObservableObject, IScreenModel, IDisposable
{
    private readonly IStructureService _service;
    private readonly IClock _clock;
    private readonly OpenedFolder _folder;
    private readonly ISettingsChangeSource _changes;
    private readonly Func<StructureJudgment, bool> _holdsReview;
    private readonly Action<StructureJudgment> _openReview;
    private readonly DispatcherTimer _undoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
    private StructureChange _created;
    private StructureChange _removed;
    private string _removedName;

    public ArchitectureViewModel(ArchitectureParts parts)
    {
        _service = parts.Service;
        _clock = parts.Clock;
        _folder = parts.Folder;
        _changes = parts.Changes;
        _holdsReview = parts.HoldsReview;
        _openReview = parts.OpenReview;
        _changes.Changed += OnFileChanged;
        _undoTimer.Tick += OnUndoTick;
    }

    public event Action Changed;
    public event Action<string> OpenFileRequested;

    public StructureReport Report { get; private set; } = new StructureReport(Array.Empty<StructureModuleReport>(), new StructureDirectionLists(null, null), Array.Empty<StructureDirection>(), null);
    public ModuleLayers Layers { get; private set; } = new ModuleLayers(new StructureReport(Array.Empty<StructureModuleReport>(), new StructureDirectionLists(null, null), Array.Empty<StructureDirection>(), null));
    public StructureModuleReport Selected { get; private set; }
    public string SelectedName
    {
        get { return Selected == null || Selected.Name == null ? string.Empty : Selected.Name; }
    }
    public string MoreName
    {
        get { return "More for " + SelectedName; }
    }
    public IReadOnlyList<string> MayUse
    {
        get { return ListsAreAbsent || Selected == null || Selected.MayUse == null ? Array.Empty<string>() : Selected.MayUse; }
    }
    public IReadOnlyList<string> UsedBy
    {
        get { return ListsAreAbsent || Selected == null || Selected.UsedBy == null ? Array.Empty<string>() : Selected.UsedBy; }
    }
    public bool HasModules
    {
        get { return Selected != null; }
    }
    public string Banner { get; private set; }
    public bool HasBanner
    {
        get { return Banner != null; }
    }
    public string Notice { get; private set; }
    public bool HasNotice
    {
        get { return Notice != null; }
    }
    public bool CanOpenFile
    {
        get { return File.Exists(_folder.SettingsPath); }
    }
    public bool IsWritable { get; private set; }
    public bool CanEdit
    {
        get { return IsWritable && !EditingName; }
    }
    public bool EditingName { get; private set; }
    public bool HasUndo
    {
        get { return _removed != null; }
    }
    public string UndoText
    {
        get { return _removedName == null ? null : $"'{_removedName}' removed."; }
    }
    public string Count
    {
        get { return Report.CountSentence; }
    }
    public string Judgment
    {
        get { return Report.JudgmentSentence(_clock.Now); }
    }
    public bool IsUnjudged
    {
        get { return Report.LastJudgment == null; }
    }
    public bool IsClean
    {
        get { return !IsUnjudged && ActiveBreaches.Count == 0; }
    }
    public bool HasJudgedBreaches
    {
        get { return ActiveBreaches.Count > 0; }
    }
    public IReadOnlyList<StructureDirection> Directions
    {
        get { return ListsAreAbsent ? Array.Empty<StructureDirection>() : Report.AllowedDirections; }
    }
    public IReadOnlyList<StructureBreach> ActiveBreaches { get; private set; } = Array.Empty<StructureBreach>();
    public StructureBreach DrawnBreach
    {
        get { return ActiveBreaches.Count == 0 ? null : ActiveBreaches[0]; }
    }
    public StructureBreach SelectedBreach
    {
        get
        {
            foreach(var breach in ActiveBreaches)
            {
                if(IsFromSelected(breach))
                    return breach;
            }

            return null;
        }
    }
    public bool HasSelectedBreach
    {
        get { return SelectedBreach != null; }
    }
    public bool HasMoreBreaches
    {
        get { return MoreBreaches != null; }
    }
    public bool CanOpenReview
    {
        get { return HasSelectedBreach && Report.LastJudgment != null && _holdsReview(Report.LastJudgment); }
    }
    public IReadOnlyList<StructureBreach> ShownBreaches
    {
        get
        {
            var shown = new List<StructureBreach>();

            foreach(var breach in ActiveBreaches)
            {
                if(!IsFromSelected(breach))
                    continue;

                shown.Add(breach);

                if(shown.Count == 3)
                    break;
            }

            return shown;
        }
    }

    public string MoreBreaches
    {
        get
        {
            var more = -3;

            foreach(var breach in ActiveBreaches)
            {
                if(IsFromSelected(breach))
                    more++;
            }

            return more > 0 ? $"and {more} more" : null;
        }
    }

    public string BreachContext
    {
        get
        {
            var judgment = Report.LastJudgment;

            if(judgment == null)
                return string.Empty;

            return $"Found by the {Report.JudgmentScope(_clock.Now)}. " +
                (judgment.Folder == null ? "It blocks the push." : "It would block a push.");
        }
    }

    private bool ListsAreAbsent
    {
        get { return Report.Directions != null && Report.Directions.Allow == null && Report.Directions.Forbid == null; }
    }

    public void Choose(string name)
    {
        if(string.CompareOrdinal(name, SelectedName) == 0 || EditingName)
            return;

        var module = FindModule(name);

        if(module == null)
            return;

        Selected = module;
        Publish();
    }

    public string DirectionRefusal(string from, string to)
    {
        if(string.CompareOrdinal(from, to) == 0)
            return "A module may always use itself.";

        if(IsAllowed(from, to) || ListsAreAbsent)
            return null;

        var remaining = new Stack<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        remaining.Push(to);
        while(remaining.TryPop(out var name))
        {
            if(string.CompareOrdinal(name, from) == 0)
                return $"{from} may not use a module above it";

            if(!seen.Add(name))
                continue;

            var module = FindModule(name);

            if(module == null)
                continue;

            foreach(var target in module.MayUse)
            {
                remaining.Push(target);
            }
        }

        return null;
    }

    public bool IsAllowed(string from, string to)
    {
        if(ListsAreAbsent)
            return false;

        var module = FindModule(from);

        return module != null && module.MayUse.Contains(to);
    }

    public void SetDirection(string from, string to, bool allow)
    {
        var refusal = allow ? DirectionRefusal(from, to) : null;

        if(refusal != null)
        {
            Notice = refusal;
            Publish();
            return;
        }

        Apply(new ArchitectureEdit { Kind = ArchitectureEditKind.Direction, Module = from, Value = to, Allow = allow });
    }

    public bool SavePart(string kind, string pattern)
    {
        return Apply(new ArchitectureEdit { Kind = ArchitectureEditKind.AddPart, Module = SelectedName, Value = kind + ":" + pattern }) != null;
    }

    public void RemovePart(StructurePart part)
    {
        Apply(new ArchitectureEdit { Kind = ArchitectureEditKind.RemovePart, Module = SelectedName, Value = part.ToString() });
    }

    public void StartRename()
    {
        if(!CanEdit || !HasModules)
            return;

        EditingName = true;
        Publish();
    }

    public void FinishName(string name)
    {
        if(!EditingName || !IsWritable)
            return;

        if(string.CompareOrdinal(name, SelectedName) != 0)
        {
            var edit = new ArchitectureEdit { Kind = ArchitectureEditKind.Rename, Module = SelectedName, Value = name };

            if(Apply(edit, name, true) == null)
                return;
        }

        _created = null;
        EditingName = false;
        Publish();
    }

    public void CancelName()
    {
        var created = _created;

        _created = null;
        EditingName = false;
        if(created != null)
        {
            Restore(created, null);
        }
        else
        {
            Publish();
        }
    }

    [RelayCommand]
    private void Again()
    {
        Notice = null;
        Reload();
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void NewModule()
    {
        var number = Report.Modules.Count + 1;

        while(FindModule($"module-{number}") != null)
            number++;

        var name = $"module-{number}";

        _created = Apply(new ArchitectureEdit { Kind = ArchitectureEditKind.AddModule, Module = name }, name);
        if(_created != null)
        {
            EditingName = true;
            Publish();
        }
    }

    [RelayCommand]
    private void AllowBreach()
    {
        var breach = SelectedBreach;

        if(breach != null)
            SetDirection(breach.FromModule, breach.ToModule, true);
    }

    [RelayCommand]
    private void OpenReview()
    {
        if(CanOpenReview && Report.LastJudgment != null)
            _openReview(Report.LastJudgment);
    }

    [RelayCommand]
    private void OpenFile()
    {
        var requested = OpenFileRequested;

        if(CanOpenFile && requested != null)
            requested(_folder.SettingsPath);
    }

    [RelayCommand]
    private void RemoveModule()
    {
        if(!CanEdit || !HasModules)
            return;

        var name = SelectedName;
        var neighbour = NeighbourOf(name);
        var removed = Apply(new ArchitectureEdit { Kind = ArchitectureEditKind.RemoveModule, Module = name }, neighbour);

        if(removed == null)
            return;

        _removed = removed;
        _removedName = name;
        _undoTimer.Start();
        Publish();
    }

    [RelayCommand]
    private void Undo()
    {
        if(!CanEdit || _removed == null)
            return;

        Restore(_removed, _removedName);
        ClearUndo();
    }

    private void Restore(StructureChange change, string select)
    {
        try
        {
            _service.Undo(Path.GetDirectoryName(_folder.SettingsPath), change);
            Reload(select);
        }
        catch(Exception exception) when(exception is RuleChangeException || exception is SettingsException)
        {
            ShowFailure(exception);
        }
    }

    private StructureChange Apply(ArchitectureEdit edit, string select = null, bool whileRenaming = false)
    {
        if(!IsWritable || (EditingName && !whileRenaming))
            return null;

        try
        {
            var change = edit.Apply(_service, Path.GetDirectoryName(_folder.SettingsPath));

            ClearUndo();
            Notice = change.Message.Contains("Every other use", StringComparison.Ordinal) ? change.Message : null;
            Reload(select);
            return change;
        }
        catch(Exception exception) when(exception is RuleChangeException || exception is SettingsException)
        {
            ShowFailure(exception);
            return null;
        }
    }

    private void ShowFailure(Exception exception)
    {
        var readOnly = exception.Message.Contains("could not be written", StringComparison.OrdinalIgnoreCase) ||
            exception.Message.Contains("read-only", StringComparison.OrdinalIgnoreCase);

        Notice = readOnly ? null : exception.Message;
        if(readOnly)
        {
            IsWritable = false;
            Banner = "commitfence.json cannot be written: it is read-only.";
        }

        Publish();
    }

    private void OnFileChanged()
    {
        Reload();
    }

    private void Reload(string select = null)
    {
        var current = select;

        if(current == null && Selected != null)
            current = Selected.Name;

        try
        {
            Report = _service.Show(Path.GetDirectoryName(_folder.SettingsPath));
            Layers = new ModuleLayers(Report with { AllowedDirections = Directions });
            ActiveBreaches = Report.ActiveBreaches;
            if(EditingName && FindModule(current) == null)
            {
                EditingName = false;
                _created = null;
            }

            Selected = PickModule(current);
            IsWritable = CanOpenFile && !new FileInfo(_folder.SettingsPath).IsReadOnly;
            Banner = IsWritable ? null : "commitfence.json cannot be written: it is read-only.";
        }
        catch(SettingsException exception)
        {
            Banner = SettingsFileName.FormatError(_folder.SettingsPath, exception);
            IsWritable = false;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            Banner = exception.Message;
            IsWritable = false;
        }

        Publish();
    }

    private StructureModuleReport FindModule(string name)
    {
        foreach(var module in Report.Modules)
        {
            if(string.CompareOrdinal(module.Name, name) == 0)
                return module;
        }

        return null;
    }

    private bool IsFromSelected(StructureBreach breach)
    {
        return string.CompareOrdinal(breach.FromModule, SelectedName) == 0;
    }

    private StructureModuleReport PickModule(string current)
    {
        var selected = FindModule(current);

        if(selected != null)
            return selected;

        var breach = DrawnBreach;

        selected = FindModule(breach == null ? null : breach.FromModule);

        if(selected != null)
            return selected;

        var connections = -1;

        foreach(var module in Report.Modules)
        {
            var count = module.MayUse.Count + module.UsedBy.Count;

            if(selected != null && count <= connections)
                continue;

            selected = module;
            connections = count;
        }

        return selected;
    }

    private string NeighbourOf(string name)
    {
        // The selected module belongs to one layer.
        foreach(var row in Layers.Rows)
        {
            for(var i = 0; i < row.Count; i++)
            {
                if(string.CompareOrdinal(row[i], name) != 0)
                    continue;

                if(i + 1 < row.Count && row[i + 1] != null)
                    return row[i + 1];

                return i > 0 ? row[i - 1] : null;
            }
        }

        throw new InvalidOperationException("The selected module has no layer.");
    }

    private void OnUndoTick(object sender, EventArgs args)
    {
        ClearUndo();
    }

    private void ClearUndo()
    {
        _undoTimer.Stop();
        if(_removed == null)
            return;

        _removed = null;
        _removedName = null;
        Publish();
    }

    private void Publish()
    {
        OnPropertyChanged(string.Empty);
        NewModuleCommand.NotifyCanExecuteChanged();
        var changed = Changed;

        if(changed != null)
            changed();
    }

    public void Dispose()
    {
        _undoTimer.Stop();
        _changes.Changed -= OnFileChanged;
        _changes.Dispose();
    }
}