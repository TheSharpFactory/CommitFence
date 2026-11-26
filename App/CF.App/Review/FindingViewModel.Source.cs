using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The head of the code of a finding: which version the lines are, and the way to open the file at the line, with what is true of the
/// copy on disk. The lines stay the reviewed ones; the head says when the copy has moved on.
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

    /// <summary>
    /// The words before the commit: "As pushed, in commit ", "As staged", "As in the last commit, ".
    /// </summary>
    public string HeadBefore
    {
        get
        {
            return Origin?.Kind switch
            {
                ReviewKind.Push => "As pushed, in commit ",
                ReviewKind.Folder => "As in the last commit, ",
                ReviewKind.Staged => "As staged",
                _ => "As staged"
            };
        }
    }

    /// <summary>
    /// The commit, drawn in the code face; empty for the staged changes.
    /// </summary>
    public string HeadCode
    {
        get { return IsStagedOrigin ? string.Empty : Origin?.Commit ?? string.Empty; }
    }

    public bool HasHeadCode
    {
        get { return HeadCode.Length > 0; }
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
    /// The line the button opens: the one the code is found on now when it moved, the top of the file when the code is not found
    /// in it, else the finding's own.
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

    public string OpenSourceTip
    {
        get
        {
            if(!HasEditor)
                return _noEditorTip;

            if(CopyState == SourceCopyState.Lost)
                return $"Open {_finding.File} at its top in {EditorName} (Ctrl+O)";

            return $"Open {_finding.File} at line {OpenLineNumber} in {EditorName} (Ctrl+O)";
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
    /// Whether the head says something about the copy on disk.
    /// </summary>
    public bool HasCopyNote
    {
        get { return HasCodeHead && CopyState != SourceCopyState.Same; }
    }

    public string CopyNoteBefore
    {
        get
        {
            var name = Path.GetFileName(_finding.File ?? string.Empty);
            if(CopyState == SourceCopyState.Gone)
                return $"{name} is no longer on disk.";

            if(CopyState == SourceCopyState.Lost)
                return "The line could not be found in the file on disk; it opens at the top.";

            return IsStagedOrigin ? "Your copy on disk has unstaged changes" : "Your copy on disk has changed since commit ";
        }
    }

    public string CopyNoteCode
    {
        get { return CopyState is SourceCopyState.Gone or SourceCopyState.Lost || IsStagedOrigin ? string.Empty : HeadCode; }
    }

    public string CopyNoteAfter
    {
        get
        {
            return CopyState switch
            {
                SourceCopyState.Found => $". This code is now on line {OpenLineNumber}.",
                SourceCopyState.Lost => string.Empty,
                SourceCopyState.Gone => string.Empty,
                SourceCopyState.Same => string.Empty,
                _ => string.Empty
            };
        }
    }

    /// <summary>
    /// The head's whole note, as one sentence, for the spoken name and for a test.
    /// </summary>
    public string CopyNote
    {
        get { return HasCopyNote ? CopyNoteBefore + CopyNoteCode + CopyNoteAfter : string.Empty; }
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
        foreach(var name in new[] { nameof(OpenLineNumber), nameof(OpenSourceText), nameof(CanOpenSource), nameof(OpenSourceTip), nameof(OpenSourceSpokenName), nameof(HasCopyNote), nameof(CopyNoteBefore), nameof(CopyNoteCode), nameof(CopyNoteAfter), nameof(CopyNote), nameof(HasEditor) })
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
