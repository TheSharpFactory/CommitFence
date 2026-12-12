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
    private static string NotReviewedWords { get; } = "Not reviewed";
    private static string NotCheckedWords { get; } = "Not checked";

    private readonly Action<FileGroupViewModel> _show;
    private readonly bool _saysNotChecked;

    public PanelFileViewModel(PanelFileParts parts)
    {
        Path = parts.Path;
        Group = parts.Group;
        _show = parts.Show;
        NotReviewedReason = parts.NotReviewedReason;
        HasOtherRulesFindings = parts.HasOtherRulesFindings;
        IsNew = parts.IsNew;
        ReservesStatus = parts.ReservesStatus;
        _saysNotChecked = parts.SaysNotChecked;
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
    /// The note of a file that was not reviewed: "Not checked" in the review of the unstaged changes, "Not reviewed" in the others.
    /// </summary>
    public string NotReviewedLabel
    {
        get
        {
            return _saysNotChecked ? NotCheckedWords : NotReviewedWords;
        }
    }

    /// <summary>
    /// Whether the file has findings that the rule chosen in a folder review leaves out of the list.
    /// </summary>
    public bool HasOtherRulesFindings { get; }

    /// <summary>
    /// A file new to git in a review of the unstaged changes: the row carries the note "new" after its counts. The result of the
    /// review says so; nothing here looks at git.
    /// </summary>
    public bool IsNew { get; }

    /// <summary>
    /// Whether the list holds a row that says "new": then every row of it keeps the note's column, so the counts of a new file and of
    /// a changed one stand at the same place. Never for a list without such a row, and so never outside the unstaged review.
    /// </summary>
    public bool ReservesStatus { get; }

    /// <summary>
    /// The width the status column takes at the right end of the row: the 12 that parts it from the counts and the 28 of the column,
    /// or nothing.
    /// </summary>
    public double StatusColumnWidth
    {
        get
        {
            return ReservesStatus ? ReservedStatusWidth : 0;
        }
    }

    private static double ReservedStatusWidth { get; } = 40;

    /// <summary>
    /// How many columns "Not reviewed", "Not checked" or "Other rules" spans: the counts and the status column, ending at the row's right edge, or
    /// only the counts when the status column holds "new".
    /// </summary>
    public int NoteSpan
    {
        get
        {
            return IsNew ? 1 : 2;
        }
    }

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

            if(IsClean)
                return $"{path}, no findings";

            return _saysNotChecked ? $"{path}, could not be checked: {NotReviewedReason}" : $"{path}, not reviewed: {NotReviewedReason}";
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