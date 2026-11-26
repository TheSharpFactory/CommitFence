using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Review;

internal sealed partial class CleanFilesViewModel : ObservableObject
{
    public CleanFilesViewModel(IReadOnlyList<string> files, int total, ReviewKind kind, bool inPanel)
    {
        Rows = files.Select(path => new CleanFileRowViewModel(path, inPanel)).ToList();
        CountText = files.Count.ToString(CultureInfo.CurrentCulture);
        CountSuffix = files.Count == 1 ? " more file, clean" : " more files, all clean";
        ListName = files.Count == 1 ? "1 clean file" : $"{files.Count} clean files";
        Summary = new CleanFilesSummaryViewModel($"All {total} files of {ScopeName(kind)} are listed: {total - files.Count} above, {files.Count} here.");
        StickyRows = [.. Rows, Summary];
    }

    public static string ScopeName(ReviewKind kind, string push = "the push")
    {
        return kind switch
        {
            ReviewKind.Staged => "the staged changes",
            ReviewKind.Folder => "the folder",
            ReviewKind.Push => push,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    public IReadOnlyList<CleanFileRowViewModel> Rows { get; }

    public IReadOnlyList<ReviewListItemViewModel> StickyRows { get; }

    public string CountText { get; }

    public string CountSuffix { get; }

    public string Name
    {
        get { return CountText + CountSuffix; }
    }

    public string ListName { get; }

    public CleanFilesSummaryViewModel Summary { get; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    public event Action? ExpandedChanged;

    partial void OnIsExpandedChanged(bool value)
    {
        ExpandedChanged?.Invoke();
    }
}
