using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The head of the code of a finding: the way to open the file at the line, a tag with the state of the copy on disk, then which copy of
/// the file the lines are, in at most two lines, and when the file is gone what to do. The lines stay the reviewed ones; the head says when the copy has moved on, and a box of two number
/// columns shows where the code is on disk.
/// </summary>
internal sealed partial class FindingSourceViewModel : ObservableObject
{
    private static string NoEditorTip { get; } = "No editor that opens at a line was found.";

    private readonly Finding _finding;
    private readonly string _content;
    private readonly Action _copyRead;
    private SourceCopyAnswer _copy;

    public FindingSourceViewModel(FindingParts parts, Action copyRead)
    {
        _finding = parts.Finding;
        _content = parts.Content;
        Origin = parts.Origin;
        _copyRead = copyRead;
    }

    /// <summary>
    /// Where the code comes from and how to open it; nothing for a result that has no files on disk to open.
    /// </summary>
    private CodeOrigin Origin { get; }

    private bool HasSourcePath
    {
        get { return Origin != null && _finding.File != null; }
    }

    public bool HasCodeHead
    {
        get { return HasSourcePath && _finding.Line.HasValue; }
    }

    private bool IsStagedOrigin
    {
        get { return Origin != null && Origin.Kind == ReviewKind.Staged; }
    }

    /// <summary>
    /// The lines are the working copy a review of the unstaged changes read from disk: no commit or staged copy holds them.
    /// </summary>
    private bool IsWorkingOrigin
    {
        get { return Origin != null && Origin.Kind == ReviewKind.Unstaged; }
    }

    private string EditorName
    {
        get
        {
            var name = Origin == null ? null : Origin.EditorName();

            return name == null ? string.Empty : name;
        }
    }

    public bool HasEditor
    {
        get { return EditorName.Length > 0; }
    }

    private SourceCopyState CopyState
    {
        get { return _copy == null ? SourceCopyState.NotCompared : _copy.State; }
    }

    /// <summary>
    /// The lines are the same on disk, but the rest of the file is not what the review read.
    /// </summary>
    private bool ChangedElsewhere
    {
        get { return _copy != null && _copy.ChangedElsewhere; }
    }

    /// <summary>
    /// The line the button opens: the one the code is found on now when it moved, the top of the file when the code is not found in it
    /// exactly once or the copy was not compared (a guessed line can be another method), else the finding's own.
    /// </summary>
    public int OpenLineNumber
    {
        get
        {
            if(OpensAtTop)
                return 1;

            if(_copy != null)
                return _copy.Line;

            return _finding.Line.HasValue ? _finding.Line.Value : 1;
        }
    }

    private bool OpensAtTop
    {
        get
        {
            var state = CopyState;

            return state == SourceCopyState.Lost || state == SourceCopyState.Ambiguous || state == SourceCopyState.NotCompared;
        }
    }

    public string OpenSourceText
    {
        get { return HasEditor && !OpensAtTop ? $"Open at line {OpenLineNumber}" : "Open the file"; }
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
                return NoEditorTip;

            return OpensAtTop ? $"Open {_finding.File} at its top in {EditorName} (Ctrl+O)" : $"Open {_finding.File} at line {OpenLineNumber} in {EditorName} (Ctrl+O)";
        }
    }

    public string OpenSourceSpokenName
    {
        get
        {
            var name = FileName();

            if(!HasEditor)
                return $"Open {name}";

            if(CopyState == SourceCopyState.Found)
                return $"Open {name} at line {OpenLineNumber}, where this code is now";

            if(OpensAtTop)
                return $"Open {name} at its top in {EditorName}";

            return $"Open {name} at line {OpenLineNumber} in {EditorName}";
        }
    }

    /// <summary>
    /// The state of the copy on disk, as the tag says it: "Same as on disk" only after a comparison that found it the same.
    /// </summary>
    public string CopyTag
    {
        get
        {
            switch(CopyState)
            {
                case SourceCopyState.Same:
                    return "Same as on disk";
                case SourceCopyState.Found:
                    return $"Moved to line {OpenLineNumber}";
                case SourceCopyState.Lost:
                    return "Not found on disk";
                case SourceCopyState.Ambiguous:
                    return "Found more than once on disk";
                case SourceCopyState.Gone:
                    return "Not on disk";
                default:
                    return "Not compared";
            }
        }
    }

    public bool TagIsSame
    {
        get { return CopyState == SourceCopyState.Same; }
    }

    public bool TagIsMoved
    {
        get { return CopyState == SourceCopyState.Found; }
    }

    public bool TagIsGone
    {
        get { return CopyState == SourceCopyState.Gone; }
    }

    public bool TagIsLost
    {
        get { return CopyState == SourceCopyState.Lost; }
    }

    public bool TagIsAmbiguous
    {
        get { return CopyState == SourceCopyState.Ambiguous; }
    }

    public bool TagIsNotCompared
    {
        get { return CopyState == SourceCopyState.NotCompared; }
    }

    /// <summary>
    /// What the head says after its tag, with the code in backticks: which copy the lines are, then what the copy on disk did since. It
    /// stands in at most two lines.
    /// </summary>
    public string HeadText
    {
        get { return WhichCopy() + OnDisk(); }
    }

    /// <summary>
    /// What to do when the file is gone, under the head's line and outside its two-line limit; nothing otherwise.
    /// </summary>
    public string GoneText
    {
        get { return CopyState == SourceCopyState.Gone ? WhenGone() : string.Empty; }
    }

    public bool HasGoneText
    {
        get { return CopyState == SourceCopyState.Gone; }
    }

    /// <summary>
    /// The head's whole text as one sentence, with its tag first, for the spoken name and for a test.
    /// </summary>
    public string CopyNote
    {
        get { return $"{CopyTag}. {HeadText}{(HasGoneText ? " " + GoneText : string.Empty)}".Replace("`", string.Empty, StringComparison.Ordinal); }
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
            if(Origin == null)
                return "Pushed";

            switch(Origin.Kind)
            {
                case ReviewKind.Staged:
                    return "Staged";
                case ReviewKind.Folder:
                    return "Committed";
                case ReviewKind.Unstaged:
                    return "Reviewed";
                default:
                    return "Pushed";
            }
        }
    }

    private string WhichCopy()
    {
        if(Origin == null)
            return string.Empty;

        var commit = Origin.Commit;
        var hasCommit = !string.IsNullOrEmpty(commit);

        switch(Origin.Kind)
        {
            case ReviewKind.Staged:
                return hasCommit ? $"The staged copy, on top of commit `{commit}`." : "The staged copy, for the first commit.";
            case ReviewKind.Folder:
                return "The copy in the working folder when the review ran.";
            case ReviewKind.Unstaged:
                return Origin.ReviewedAt.Length > 0 ? $"Your working copy, as reviewed at {Origin.ReviewedAt}." : "Your working copy, as this review read it.";
            case ReviewKind.Push:
                return hasCommit ? $"Commit `{commit}` in this push." : "The copy in this push.";
            default:
                return string.Empty;
        }
    }

    private string OnDisk()
    {
        var changed = ChangedWords();

        switch(CopyState)
        {
            case SourceCopyState.Found:
                return $" Your copy on disk {changed}.";
            case SourceCopyState.Lost:
                return $" Your copy on disk {changed}, and this code was not found in it, so the file opens at the top.";
            case SourceCopyState.Ambiguous:
                return $" Your copy on disk {changed}, and this code is found in it more than once, so the file opens at the top.";
            case SourceCopyState.NotCompared:
                return $" Your copy on disk was not compared: {NotComparedReason()}.";
            case SourceCopyState.Same:
                return ChangedElsewhere ? " The file changed elsewhere since; these lines did not." : string.Empty;
            default:
                return string.Empty;
        }
    }

    private string ChangedWords()
    {
        if(IsStagedOrigin)
            return "has changed since you staged it";

        return IsWorkingOrigin ? "has changed since the review" : "has changed since";
    }

    private string NotComparedReason()
    {
        if(_copy == null || _copy.Reason == null)
            return SourceCopy.ReviewedCopyMissing;

        var reason = _copy.Reason.Trim().TrimEnd('.');

        return reason.Length == 0 ? SourceCopy.ReviewedCopyMissing : reason;
    }

    private string WhenGone()
    {
        var name = FileName();

        if(IsWorkingOrigin)
            return $"`{name}` is not on disk now. If you renamed it, review again to find this code under its new name.";

        return IsStagedOrigin
            ? $"`{name}` is not on disk now, but its staged copy is what the next commit would record. Stage the deletion or restore the file, then review again."
            : $"`{name}` is not on disk now. If you renamed or deleted it, commit that, then review again.";
    }

    private string FileName()
    {
        return Path.GetFileName(_finding.File == null ? string.Empty : _finding.File);
    }

    /// <summary>
    /// The number of a reviewed line on the copy on disk, or nothing when that line was not matched there. The code was found as one block,
    /// so the lines around it move as it did; a line whose text is not where it should be is left without a number, because it may
    /// have moved on its own as well as gone.
    /// </summary>
    private int? DiskNumberOf(int number)
    {
        if(_copy == null || _copy.Disk == null || _content == null || !_finding.Line.HasValue)
            return null;

        var onDisk = number + _copy.Line - _finding.Line.Value;

        if(onDisk < 1 || onDisk > _copy.Disk.Count)
            return null;

        var reviewed = Excerpt.Around(_content, number, 0);

        if(reviewed.Count == 0)
            return null;

        var line = reviewed[0];
        var text = _content.AsSpan().Slice(line.Start, line.End - line.Start).Trim();
        var disk = _copy.Disk[onDisk - 1];

        return disk != null && text.SequenceEqual(disk.AsSpan()) ? onDisk : null;
    }

    public IReadOnlyList<CodeLineViewModel> BuildLines(bool isBlock)
    {
        if(_content == null || !_finding.Line.HasValue)
            return null;

        return CodeAround.Cut(new CodeCutRequest
        {
            Content = _content,
            Line = _finding.Line.Value,
            IsBlock = isBlock,
            DiskNumber = HasTwoNumbers ? DiskNumberOf : null,
            NumberHead = FirstNumberHead
        });
    }

    // Refresh when the finding opens and when its file is opened. The disk copy can change between the two.
    public void ReadCopy()
    {
        if(!HasCodeHead)
            return;

        _copy = SourceCopy.Compare(_content, SourcePath(), _finding.Line.Value);
        _copyRead();

        foreach(var name in new string[]
        {
            nameof(OpenLineNumber), nameof(OpenSourceText), nameof(CanOpenSource), nameof(ShowsOpenSource),
            nameof(ShowsReviewAgain), nameof(OpenSourceTip), nameof(OpenSourceSpokenName), nameof(CopyTag),
            nameof(TagIsSame), nameof(TagIsMoved), nameof(TagIsGone), nameof(TagIsLost), nameof(TagIsAmbiguous),
            nameof(TagIsNotCompared), nameof(GoneText), nameof(HasGoneText), nameof(HeadText), nameof(CopyNote),
            nameof(HasTwoNumbers), nameof(HasEditor)
        })
        {
            OnPropertyChanged(name);
        }

        OpenSourceCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanOpenSource))]
    private void OpenSource()
    {
        if(!HasSourcePath)
            return;

        ReadCopy();

        if(CopyState == SourceCopyState.Gone)
            return;

        Origin.OpenSource(SourcePath(), OpenLineNumber);
    }

    private string SourcePath()
    {
        return Path.Combine(Origin.RepositoryRoot, _finding.File.Replace('/', Path.DirectorySeparatorChar));
    }
}