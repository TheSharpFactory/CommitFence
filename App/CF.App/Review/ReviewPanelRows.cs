using System;
using System.Collections.Generic;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// Builds the Files panel of a review from its result and the files the main list shows: one row per file, the head that counts
/// them, and the disclosure of the clean files when there are too many to name.
/// </summary>
internal sealed class ReviewPanelRows
{
    private static int CleanFilesNamed { get; } = 8;

    private readonly ReviewResult _result;
    private readonly IReadOnlyList<FileGroupViewModel> _groups;
    private readonly List<string> _paths;
    private readonly List<PanelFileViewModel> _files;

    public ReviewPanelRows(ReviewResult result, IReadOnlyList<FileGroupViewModel> groups, Action<FileGroupViewModel> showFile)
    {
        _result = result;
        _groups = groups;
        _paths = ReviewFileRows.FilePaths(result);
        _files = ReviewFileRows.PanelRows(result, _paths, groups, showFile);
    }

    /// <summary>
    /// Whether a review with no findings covered files and found every one of them clean: the main column then says so in one line.
    /// </summary>
    public bool AllClean
    {
        get
        {
            if(_result.Outcome != ReviewOutcome.Clean || _files.Count == 0)
                return false;

            foreach(var file in _files)
            {
                if(!file.IsClean)
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// The panel of a review just shown. The clean files go into the disclosure when there are more of them than the panel names.
    /// </summary>
    public ReviewPanelViewModel Build(ReviewKind kind, string chosenRule)
    {
        var clean = new List<string>();

        foreach(var file in _files)
        {
            if(file.IsClean)
                clean.Add(file.Path);
        }

        var collapse = clean.Count > CleanFilesNamed;
        var disclosure = collapse ? new CleanFilesViewModel(clean, clean.Count < _paths.Count) : null;

        return new ReviewPanelViewModel(Rows(kind, collapse), Head(kind, chosenRule), disclosure);
    }

    /// <summary>
    /// The panel of a folder review again, in step with the rule chosen: every file stays listed, here or in the main list, and the
    /// disclosure of the clean files stays as it is.
    /// </summary>
    public ReviewPanelViewModel Refresh(CleanFilesViewModel clean, string chosenRule)
    {
        return new ReviewPanelViewModel(Rows(ReviewKind.Folder, clean != null), Head(ReviewKind.Folder, chosenRule), clean);
    }

    /// <summary>
    /// A folder review shows its files with findings in the main list, so the panel leaves those out; the others stay, and the
    /// clean ones go into the disclosure when it has them.
    /// </summary>
    private List<PanelFileViewModel> Rows(ReviewKind kind, bool collapse)
    {
        var rows = new List<PanelFileViewModel>();

        foreach(var file in _files)
        {
            var inDisclosure = collapse && file.IsClean;
            var inMainList = kind == ReviewKind.Folder && file.HasFindings;

            if(!inDisclosure && !inMainList)
                rows.Add(file);
        }

        return rows;
    }

    private string Head(ReviewKind kind, string chosenRule)
    {
        var total = _paths.Count;
        var count = ReviewFileRows.FilesOf(_groups);
        var withFindings = count == 0 ? "none with findings" : $"{count} with findings";

        if(kind == ReviewKind.Staged)
            return $"{total} staged, {withFindings}";

        if(kind == ReviewKind.Unstaged)
            return $"{total} changed, {withFindings}";

        if(kind == ReviewKind.Folder && chosenRule != null)
            return $"{total} in this folder, {count} with findings of {chosenRule}";

        if(kind == ReviewKind.Folder)
            return $"{total} in this folder, {withFindings}";

        if(kind == ReviewKind.Push)
            return $"{total} in this push, {withFindings}";

        throw new ArgumentOutOfRangeException(nameof(kind));
    }
}