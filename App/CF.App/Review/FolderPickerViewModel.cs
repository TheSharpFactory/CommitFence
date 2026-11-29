using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Review;

/// <summary>
/// The picker of the folder review: the folder or project file it is of, the button that names it, and the list that opens under
/// it with the whole repository, the last ones reviewed and the system's dialogs.
/// </summary>
internal sealed partial class FolderPickerViewModel : ObservableObject
{
    private static int RecentFolders { get; } = 5;

    private readonly OpenedFolder _folder;
    private readonly List<string> _recent = new List<string>();

    public FolderPickerViewModel(OpenedFolder folder)
    {
        _folder = folder;
        Label = folder.Name;
    }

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
        _recent.RemoveAll(candidate => string.Equals(candidate, path, StringComparison.Ordinal));
        _recent.Insert(0, path);
        if(_recent.Count > RecentFolders)
            _recent.RemoveRange(RecentFolders, _recent.Count - RecentFolders);
    }

    partial void OnIsOpenChanged(bool value)
    {
        if(value)
            Entries = BuildPicker();
    }

    private List<FolderPickerEntryViewModel> BuildPicker()
    {
        var entries = new List<FolderPickerEntryViewModel> { new FolderPickerEntryViewModel(FolderPickerEntryKind.Whole, _folder.Name, string.Empty, string.Empty, Target.Length == 0) };

        foreach(var path in _recent)
        {
            entries.Add(new FolderPickerEntryViewModel(FolderPickerEntryKind.Recent, LabelOf(path), File.Exists(path) ? "project" : "folder", path, string.Equals(path, Target, StringComparison.Ordinal)));
        }

        entries.Add(new FolderPickerEntryViewModel(FolderPickerEntryKind.ChooseFolder, "Choose a folder...", string.Empty, string.Empty, false));
        entries.Add(new FolderPickerEntryViewModel(FolderPickerEntryKind.ChooseProject, "Choose a project file...", string.Empty, string.Empty, false));
        return entries;
    }
}