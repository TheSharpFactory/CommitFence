using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The picker of the folder review: the folder or project file it is of, the button that names it, and the list that opens under
/// it with the whole repository, the last ones reviewed and the system's dialogs.
/// </summary>
internal sealed partial class FolderPickerViewModel : ObservableObject
{
    private static int RecentFolders { get; } = 5;

    private readonly ReviewViewModel _model;
    private readonly OpenedFolder _folder;
    private readonly List<string> _recent = new List<string>();

    public FolderPickerViewModel(ReviewViewModel model, OpenedFolder folder)
    {
        _model = model;
        _folder = folder;
        Label = folder.Name;
    }

    /// <summary>
    /// Raised when the picker asks for the system's own dialog: true for a folder, false for a project file. The view answers with
    /// <see cref="ReviewViewModel.UseTarget" />.
    /// </summary>
    public event Action<bool> ChooseRequested;

    /// <summary>The words of the button: the repository's name, or the path of the folder or project file.</summary>
    [ObservableProperty]
    public partial string Label { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<FolderPickerEntryViewModel> Entries { get; set; } = new List<FolderPickerEntryViewModel>();

    /// <summary>
    /// The folder or project file the folder review is of, as a whole path; empty for the whole repository. The
    /// button's tooltip shows it, so a change is announced.
    /// </summary>
    [ObservableProperty]
    public partial string Target { get; private set; } = string.Empty;

    /// <summary>Names the folder or project file the review is of and closes the list.</summary>
    public void Use(string path)
    {
        Target = path;
        Label = LabelOf(path);
        IsOpen = false;
    }

    public string LabelOf(string path)
    {
        if(path.Length == 0)
            return _folder.Name;

        var relative = Path.GetRelativePath(_folder.FolderPath, path);
        var outside = relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative);

        return outside ? path : relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    public void Remember(string path)
    {
        for(var i = _recent.Count - 1; i >= 0; i--)
        {
            if(string.Equals(_recent[i], path, StringComparison.Ordinal))
                _recent.RemoveAt(i);
        }

        _recent.Insert(0, path);
        if(_recent.Count > RecentFolders)
            _recent.RemoveRange(RecentFolders, _recent.Count - RecentFolders);
    }

    /// <summary>
    /// Opens or closes the list; while a review runs it stays as it is.
    /// </summary>
    [RelayCommand]
    private void Toggle()
    {
        if(!_model.IsBusy)
            IsOpen = !IsOpen;
    }

    /// <summary>
    /// Names the entry's folder as what the review is of, or asks for the system's dialog.
    /// </summary>
    [RelayCommand]
    private void PickEntry(FolderPickerEntryViewModel entry)
    {
        switch(entry.Kind)
        {
            case FolderPickerEntryKind.Whole:
                _model.UseTarget(string.Empty);
                break;
            case FolderPickerEntryKind.Recent:
                _model.UseTarget(entry.Path);
                break;
            default:
                IsOpen = false;
                AskForDialog(entry.Kind == FolderPickerEntryKind.ChooseFolder);
                break;
        }
    }

    private void AskForDialog(bool folder)
    {
        if(ChooseRequested != null)
            ChooseRequested(folder);
    }

    partial void OnIsOpenChanged(bool value)
    {
        if(value)
            Entries = BuildPicker();
    }

    private List<FolderPickerEntryViewModel> BuildPicker()
    {
        var entries = new List<FolderPickerEntryViewModel> { new FolderPickerEntryViewModel(new FolderPickerEntryParts
        {
            Kind = FolderPickerEntryKind.Whole,
            Label = _folder.Name,
            Note = string.Empty,
            Path = string.Empty,
            IsTicked = Target.Length == 0
        }) };

        foreach(var path in _recent)
        {
            entries.Add(new FolderPickerEntryViewModel(new FolderPickerEntryParts
            {
                Kind = FolderPickerEntryKind.Recent,
                Label = LabelOf(path),
                Note = File.Exists(path) ? "project" : "folder",
                Path = path,
                IsTicked = string.Equals(path, Target, StringComparison.Ordinal)
            }));
        }

        entries.Add(new FolderPickerEntryViewModel(new FolderPickerEntryParts
        {
            Kind = FolderPickerEntryKind.ChooseFolder,
            Label = "Choose a folder...",
            Note = string.Empty,
            Path = string.Empty,
            IsTicked = false
        }));
        entries.Add(new FolderPickerEntryViewModel(new FolderPickerEntryParts
        {
            Kind = FolderPickerEntryKind.ChooseProject,
            Label = "Choose a project file...",
            Note = string.Empty,
            Path = string.Empty,
            IsTicked = false
        }));
        return entries;
    }
}