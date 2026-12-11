using System;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// One file in the panel of a push. A file with findings is a button that brings its line to the top of the sheet; a file
/// without is a plain line that says so, and so is a file whose findings all belong to rules the list is not showing.
/// </summary>
internal sealed partial class PanelFileViewModel : ObservableObject
{
    private readonly Action<FileGroupViewModel> _show;

    public PanelFileViewModel(PanelFileParts parts)
    {
        Path = parts.Path;
        Group = parts.Group;
        _show = parts.Show;
        NotReviewedReason = parts.NotReviewedReason;
        HasOtherRulesFindings = parts.HasOtherRulesFindings;
        IsNew = parts.IsNew;
        if(parts.Group != null)
            parts.Group.PropertyChanged += OnGroupChanged;
    }

    public FileGroupViewModel Group { get; }

    public string Path { get; }

    /// <summary>
    /// Why the file was not reviewed, null for a file that was.
    /// </summary>
    public string NotReviewedReason { get; }

    /// <summary>
    /// Whether the file has findings that the rule chosen in a folder review leaves out of the list.
    /// </summary>
    public bool HasOtherRulesFindings { get; }

    /// <summary>
    /// A file new to git in a review of the unstaged changes: the row carries the note "new" after its counts. The result of the
    /// review says so; nothing here looks at git.
    /// </summary>
    public bool IsNew { get; }

    public bool HasFindings
    {
        get
        {
            return Group != null;
        }
    }

    /// <summary>
    /// The mark at the start of a row with findings: the worst effect among them. A file whose findings are all fixed shows the tick.
    /// </summary>
    public bool StatusIsBlock
    {
        get { return Group != null && Group.HasBlock; }
    }

    public bool StatusIsWarn
    {
        get { return Group != null && !Group.HasBlock && Group.HasWarn; }
    }

    public bool StatusIsDone
    {
        get { return IsClean || (Group != null && !Group.HasBlock && !Group.HasWarn); }
    }

    public bool IsClean
    {
        get
        {
            return Group == null && NotReviewedReason == null && !HasOtherRulesFindings;
        }
    }

    public bool IsOtherRules
    {
        get
        {
            return Group == null && NotReviewedReason == null && HasOtherRulesFindings;
        }
    }

    public bool IsNotReviewed
    {
        get
        {
            return Group == null && NotReviewedReason != null;
        }
    }

    /// <summary>
    /// The name a screen reader says: the path, "new" for a file new to git, then what the row says of it.
    /// </summary>
    public string SpokenName
    {
        get
        {
            var path = IsNew ? Path + ", new" : Path;

            if(Group != null)
                return $"{path}, {Group.SpokenCounts}. Show this file";

            if(IsOtherRules)
                return $"{path}, findings of other rules";

            return IsClean ? $"{path}, no findings" : $"{path}, not reviewed: {NotReviewedReason}";
        }
    }

    private void OnGroupChanged(object sender, PropertyChangedEventArgs e)
    {
        if(string.CompareOrdinal(e.PropertyName, nameof(FileGroupViewModel.SpokenCounts)) == 0)
            OnPropertyChanged(nameof(SpokenName));
        if(string.CompareOrdinal(e.PropertyName, nameof(FileGroupViewModel.HasBlock)) == 0 ||
            string.CompareOrdinal(e.PropertyName, nameof(FileGroupViewModel.HasWarn)) == 0)
        {
            OnPropertyChanged(nameof(StatusIsBlock));
            OnPropertyChanged(nameof(StatusIsWarn));
            OnPropertyChanged(nameof(StatusIsDone));
        }
    }

    [RelayCommand]
    private void Show()
    {
        if(Group != null && _show != null)
            _show(Group);
    }
}