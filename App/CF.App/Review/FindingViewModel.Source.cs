using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The head of the code of a finding: the way to open the file at the line, then which copy of the file the lines are and whether the
/// copy on disk is the same. The lines stay the reviewed ones; the head says when the copy has moved on, and a box of two number
/// columns shows where the code is on disk.
/// </summary>
internal sealed partial class FindingViewModel
{
    private const string _noEditorTip = "No editor that opens at a line was found.";

    private SourceCopyAnswer? _copy;

    /// <summary>
    /// Where the code comes from and how to open it; nothing for a result that has no files on disk to open.
    /// </summary>
    public CodeOrigin? Origin { get; init; }

    public bool HasCodeHead
    {
        get { return Origin != null && _finding.File != null && _finding.Line != null; }
    }

    private bool IsStagedOrigin
    {
        get { return Origin?.Kind == ReviewKind.Staged; }
    }

    private string EditorName
    {
        get { return Origin?.EditorName() ?? string.Empty; }
    }

    public bool HasEditor
    {
        get { return EditorName.Length > 0; }
    }

    private SourceCopyState CopyState
    {
        get { return _copy?.State ?? SourceCopyState.Same; }
    }

    /// <summary>
    /// The line the button opens: the one the code is found on now when it moved, the top of the file when the code is not found in it
    /// (a guessed line can be another method), else the finding's own.
    /// </summary>
    public int OpenLineNumber
    {
        get { return CopyState == SourceCopyState.Lost ? 1 : _copy?.Line ?? _finding.Line ?? 1; }
    }

    public string OpenSourceText
    {
        get { return HasEditor && CopyState != SourceCopyState.Lost ? $"Open at line {OpenLineNumber}" : "Open the file"; }
    }

    public bool CanOpenSource
    {
        get { return HasCodeHead && CopyState != SourceCopyState.Gone; }
    }

    /// <summary>
    /// The head's action while the file can be opened; when it is gone the action is to review again.
    /// </summary>
    public bool ShowsOpenSource
    {
        get { return CopyState != SourceCopyState.Gone; }
    }

    public bool ShowsReviewAgain
    {
        get { return CopyState == SourceCopyState.Gone; }
    }

    public string OpenSourceTip
    {
        get
        {
            if(!HasEditor)
                return _noEditorTip;

            return CopyState == SourceCopyState.Lost ? $"Open {_finding.File} at its top in {EditorName} (Ctrl+O)" : $"Open {_finding.File} at line {OpenLineNumber} in {EditorName} (Ctrl+O)";
        }
    }

    public string OpenSourceSpokenName
    {
        get
        {
            var name = Path.GetFileName(_finding.File ?? string.Empty);
            if(!HasEditor)
                return $"Open {name}";

            return CopyState switch
            {
                SourceCopyState.Found => $"Open {name} at line {OpenLineNumber}, where this code is now",
                SourceCopyState.Lost => $"Open {name} at its top in {EditorName}",
                SourceCopyState.Same or SourceCopyState.Gone => $"Open {name} at line {OpenLineNumber} in {EditorName}",
                _ => $"Open {name} at line {OpenLineNumber} in {EditorName}"
            };
        }
    }

    /// <summary>
    /// Whether the copy on disk is not the one that was reviewed: the head then says so in the weight of a notice.
    /// </summary>
    public bool HasCopyNote
    {
        get { return HasCodeHead && CopyState != SourceCopyState.Same; }
    }

    public bool HasNoCopyNote
    {
        get { return !HasCopyNote; }
    }

    /// <summary>
    /// What the head says, with the code in backticks: which copy the lines are, then whether the copy on disk is the same.
    /// </summary>
    public string HeadText
    {
        get { return WhichCopy() + OnDisk(); }
    }

    /// <summary>
    /// The head's whole text as one sentence, for the spoken name and for a test.
    /// </summary>
    public string CopyNote
    {
        get { return HeadText.Replace("`", string.Empty, StringComparison.Ordinal); }
    }

    /// <summary>
    /// Whether the box shows two number columns: the reviewed copy's and the copy on disk's.
    /// </summary>
    public bool HasTwoNumbers
    {
        get { return HasCodeHead && CopyState == SourceCopyState.Found; }
    }

    /// <summary>
    /// The word over the first number column: which copy the reviewed lines are.
    /// </summary>
    public string FirstNumberHead
    {
        get
        {
            return Origin?.Kind switch
            {
                ReviewKind.Staged => "Staged",
                ReviewKind.Folder => "Committed",
                ReviewKind.Push => "Pushed",
                _ => "Pushed"
            };
        }
    }

    private string WhichCopy()
    {
        var commit = Origin?.Commit ?? string.Empty;
        var hasCommit = commit.Length > 0;
        return Origin?.Kind switch
        {
            ReviewKind.Staged => hasCommit ? $"The staged copy, on top of commit `{commit}`." : "The staged copy, for the first commit.",
            ReviewKind.Folder => hasCommit ? $"The copy in the last commit, `{commit}`." : "The copy in the last commit.",
            ReviewKind.Push => hasCommit ? $"The pushed copy, commit `{commit}`." : "The pushed copy.",
            _ => string.Empty
        };
    }

    private string OnDisk()
    {
        var changed = IsStagedOrigin ? "has changed since you staged it" : "has changed since";
        var name = Path.GetFileName(_finding.File ?? string.Empty);
        var gone = IsStagedOrigin ? "but its staged copy is what the next commit would record. Stage the deletion or restore the file, then review again." : "If you renamed or deleted it, commit that, then review again.";
        return CopyState switch
        {
            SourceCopyState.Same => " Your copy on disk is the same.",
            SourceCopyState.Found => $" Your copy on disk {changed}: this code is on line {OpenLineNumber} there.",
            SourceCopyState.Lost => $" Your copy on disk {changed}, and this code was not found in it, so the file opens at the top.",
            SourceCopyState.Gone => IsStagedOrigin ? $" `{name}` is not on disk now, {gone}" : $" `{name}` is not on disk now. {gone}",
            _ => string.Empty
        };
    }

    /// <summary>
    /// The number of a reviewed line on the copy on disk, or nothing when that line was not matched there. The code was found as one block,
    /// so the lines around it move as it did; a line whose text is not where it should be is left without a number, because it may
    /// have moved on its own as well as gone.
    /// </summary>
    private int? DiskNumberOf(int number)
    {
        if(_copy?.Disk == null || _content == null || _finding.Line == null)
            return null;

        var onDisk = number + _copy.Line - _finding.Line.Value;
        var reviewed = _content.Split('\n');
        if(number < 1 || number > reviewed.Length || onDisk < 1 || onDisk > _copy.Disk.Count)
            return null;

        return string.Equals(reviewed[number - 1].Trim(), _copy.Disk[onDisk - 1], StringComparison.Ordinal) ? onDisk : null;
    }

    private void BuildLines()
    {
        if(_content == null || _finding.Line == null)
            return;

        Lines = CodeAround.Cut(_content, _finding.Line.Value, IsBlock, HasTwoNumbers ? DiskNumberOf : null, FirstNumberHead);
    }

    /// <summary>
    /// Reads the copy on disk against what the review read, and tells every binding of the head. It is read when the finding opens
    /// and again when the file is opened from it, because the file can change between the two.
    /// </summary>
    private void ReadCopy()
    {
        if(!HasCodeHead || Origin == null)
            return;

        var path = Path.Combine(Origin.RepositoryRoot, _finding.File!.Replace('/', Path.DirectorySeparatorChar));
        _copy = SourceCopy.Compare(_content, path, _finding.Line!.Value);
        BuildLines();
        foreach(var name in new[] { nameof(OpenLineNumber), nameof(OpenSourceText), nameof(CanOpenSource), nameof(ShowsOpenSource), nameof(ShowsReviewAgain), nameof(OpenSourceTip), nameof(OpenSourceSpokenName), nameof(HasCopyNote), nameof(HasNoCopyNote), nameof(HeadText), nameof(CopyNote), nameof(HasTwoNumbers), nameof(HasEditor) })
            OnPropertyChanged(name);

        OpenSourceCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanOpenSource))]
    private void OpenSource()
    {
        if(Origin == null || _finding.File == null)
            return;

        ReadCopy();
        if(CopyState == SourceCopyState.Gone)
            return;

        var path = Path.Combine(Origin.RepositoryRoot, _finding.File.Replace('/', Path.DirectorySeparatorChar));
        Origin.OpenSource(path, OpenLineNumber);
    }
}
