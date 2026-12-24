using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>
/// Makes the files of a review and the rows of their findings. A finding keeps its row, and the state of its fix, while the same
/// review is shown or filtered; when a fix is finished, the next finding that is not fixed gets the keyboard.
/// </summary>
internal sealed class ReviewFindingRows
{
    private static string EditorConfigName { get; } = ".editorconfig";

    private static int ShortCommitLength { get; } = 7;

    private static string TimeFormat { get; } = "HH:mm";

    private static int StartOpenUpTo { get; } = 20;

    private readonly ReviewViewModel _model;
    private readonly OpenedFolder _folder;
    private readonly ReviewFixQueue _fixes;
    private readonly Action<string> _showRule;
    private readonly ConditionalWeakTable<ReviewResult, ReviewFixSession> _fixSessions = new ConditionalWeakTable<ReviewResult, ReviewFixSession>();
    private string _pushCommit = string.Empty;
    private string _stagedCommit = string.Empty;
    private string _folderCommit = string.Empty;
    private string _unstagedTime = string.Empty;

    public ReviewFindingRows(ReviewViewModel model, OpenedFolder folder, IFixService fixes, Action<string> showRule)
    {
        _model = model;
        _folder = folder;
        _fixes = QueueOf(fixes);
        _showRule = showRule;
    }

    /// <summary>
    /// Keeps the short id of the commit a kind of review read, which the code of its findings names.
    /// </summary>
    public void RememberCommit(ReviewKind kind, string commit)
    {
        var shown = ShortId(commit);

        switch(kind)
        {
            case ReviewKind.Push:
                _pushCommit = shown;
                break;
            case ReviewKind.Folder:
                _folderCommit = shown;
                break;
            case ReviewKind.Staged:
                _stagedCommit = shown;
                break;
        }
    }

    /// <summary>
    /// The short id of the commit a kind of review read; empty when it is not known.
    /// </summary>
    public string CommitOf(ReviewKind kind)
    {
        switch(kind)
        {
            case ReviewKind.Push:
                return _pushCommit;
            case ReviewKind.Folder:
                return _folderCommit;
            case ReviewKind.Staged:
                return _stagedCommit;
            default:
                return string.Empty;
        }
    }

    /// <summary>
    /// Keeps the local time at which a review of the unstaged changes read the working copy, which the code of its findings names.
    /// Call it before the rows of that result are built; the other kinds of review name a commit instead and keep no time.
    /// </summary>
    public void RememberReviewTime(ReviewKind kind, DateTimeOffset reviewedAt)
    {
        if(kind == ReviewKind.Unstaged)
            _unstagedTime = reviewedAt.ToLocalTime().ToString(TimeFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The time, as hours and minutes, at which a kind of review read the working copy; empty when it is not known or the kind reads
    /// none.
    /// </summary>
    public string ReviewTimeOf(ReviewKind kind)
    {
        return kind == ReviewKind.Unstaged ? _unstagedTime : string.Empty;
    }

    public static bool HasOpenGroup(IReadOnlyList<FileGroupViewModel> groups)
    {
        foreach(var group in groups)
        {
            if(group.IsOpen)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The files of the result with their findings (of the rule asked for, when one is), most findings first, then by path. When one
    /// of the lines says "new", every line keeps the column of that note, so the counts of all of them stand at the same place.
    /// </summary>
    public List<FileGroupViewModel> BuildGroups(FileGroupsRequest request)
    {
        var files = new List<string>();
        var byFile = FindingsByFile(request.Result, files);
        var shownFiles = new List<string>();
        var shownModels = new List<List<FindingViewModel>>();
        var reservesStatus = false;

        foreach(var file in files)
        {
            var models = FindingModels(request, byFile[file]);

            if(models.Count == 0)
                continue;

            shownFiles.Add(file);
            shownModels.Add(models);
            reservesStatus = reservesStatus || IsNewFile(request, file);
        }

        var groups = new List<FileGroupViewModel>(shownFiles.Count);

        for(var i = 0; i < shownFiles.Count; i++)
        {
            groups.Add(new FileGroupViewModel(shownFiles[i], shownModels[i], StartsOpen(request.Result))
            {
                IsNew = IsNewFile(request, shownFiles[i]),
                ReservesStatus = reservesStatus
            });
        }

        StableSort.Sort(groups, CompareGroups);

        return groups;
    }

    /// <summary>
    /// Whether a file's line says "new": only in a review of the unstaged changes, for a file its discovery confirmed as added.
    /// </summary>
    private static bool IsNewFile(FileGroupsRequest request, string file)
    {
        return request.Kind == ReviewKind.Unstaged && request.Result.IsAddedFile(file);
    }

    /// <summary>
    /// Shows a finished fix when its review is still the one shown: the fixes applied, the tallies of the files, and the keyboard on
    /// the next finding.
    /// </summary>
    public void ShowFix(FindingViewModel completed, int covered, ReviewResult result)
    {
        if(!_model.IsShowing(result))
            return;

        _model.AppliedFixes.Add(covered);

        foreach(var group in _model.FileGroups)
        {
            group.RefreshFixedCount();
        }

        FocusNextFinding(completed);
    }

    /// <summary>
    /// Gives the keyboard to the first finding after the one fixed that is not fixed, else to the first such finding before it, else
    /// leaves it on the one fixed.
    /// </summary>
    private void FocusNextFinding(FindingViewModel completed)
    {
        var index = PositionOf(completed);
        var next = FirstUnfixed(index + 1, int.MaxValue);

        if(next == null)
            next = FirstUnfixed(0, index);

        if(next != null)
        {
            GroupOf(next).IsOpen = true;
            _model.FocusFinding(next);
            return;
        }

        if(index >= 0)
            _model.FocusFinding(completed);
    }

    private int PositionOf(FindingViewModel wanted)
    {
        var position = 0;

        foreach(var group in _model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                if(ReferenceEquals(finding, wanted))
                    return position;

                position++;
            }
        }

        return -1;
    }

    /// <summary>
    /// The first finding not fixed from one position of the page up to (not including) another; null when there is none.
    /// </summary>
    private FindingViewModel FirstUnfixed(int from, int upTo)
    {
        var position = 0;

        foreach(var group in _model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                if(position >= from && position < upTo && !finding.IsFixed)
                    return finding;

                position++;
            }
        }

        return null;
    }

    private FileGroupViewModel GroupOf(FindingViewModel wanted)
    {
        foreach(var group in _model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                if(ReferenceEquals(finding, wanted))
                    return group;
            }
        }

        return null;
    }

    private List<FindingViewModel> FindingModels(FileGroupsRequest request, List<Finding> fileFindings)
    {
        var models = new List<FindingViewModel>();

        foreach(var finding in fileFindings)
        {
            if(request.OnlyRule == null || string.Equals(finding.RuleId, request.OnlyRule, StringComparison.Ordinal))
                models.Add(FindingModel(request, finding, fileFindings));
        }

        return models;
    }

    private FindingViewModel FindingModel(FileGroupsRequest request, Finding finding, List<Finding> fileFindings)
    {
        var result = request.Result;
        var session = _fixSessions.GetOrCreateValue(result);

        if(session.Models.TryGetValue(finding, out var model))
            return model;

        var prepare = PreparationOf(session, result, finding);
        var rule = request.Rules[finding];
        var origin = OriginOf(result, request.Kind);
        var version = SettingVersionOf(request, finding);

        model = new FindingViewModel(new FindingParts
        {
            Finding = finding,
            FileFindings = fileFindings,
            Rule = rule,
            Content = result.SourceOf(finding),
            Origin = origin,
            StartsOpen = false,
            OpenRule = _showRule,
            IsFolderReview = request.Kind != ReviewKind.Push,
            Scope = result.Scope,
            Clipboard = CurrentClipboard,
            SettingFile = version.Length > 0 ? null : SettingFileOf(rule, origin.RepositoryRoot),
            SettingVersion = version,
            Fixes = _fixes,
            Prepare = prepare
        })
        {
            IsStagedReview = request.Kind == ReviewKind.Staged,
            IsUnstagedReview = request.Kind == ReviewKind.Unstaged
        };

        session.Models.Add(finding, model);
        session.UpdateFinding(finding, model);

        var watch = new FindingFixWatch(this, session, result);

        model.FixFinished += watch.OnFixFinished;
        model.IsOpen = StartsOpen(result) && finding.Severity == Severity.Block && !model.IsFixed;

        return model;
    }

    /// <summary>
    /// How the fix of a finding is previewed; null when it cannot be fixed here.
    /// </summary>
    private Func<Task<FixAnswer>> PreparationOf(ReviewFixSession session, ReviewResult result, Finding finding)
    {
        if(!CanFix(result, finding))
            return null;

        var request = new FixRequest(result.Repository, finding.RuleId, finding.File) { SettingsPath = _folder.SettingsPath };
        var preparation = new FixPreparation(session, _fixes, request);

        return preparation.PrepareAsync;
    }

    private bool CanFix(ReviewResult result, Finding finding)
    {
        if(_fixes == null || result.Repository == null)
            return false;

        if(finding.File == null || finding.Source != FindingSource.CodeRule)
            return false;

        var reviewed = result.RuleOf(finding);

        return reviewed != null && reviewed.Team != null && _fixes.CanFix(reviewed.Team);
    }

    /// <summary>
    /// Where the lines a finding shows come from: the commit of a push, the index, the working folder for a folder, or the working
    /// copy the review of the unstaged changes read, with the time it read it.
    /// </summary>
    private CodeOrigin OriginOf(ReviewResult result, ReviewKind kind)
    {
        return new CodeOrigin(new CodeOriginParts
        {
            Kind = kind,
            Commit = CommitOf(kind),
            RepositoryRoot = RepositoryRootOf(result),
            EditorName = CurrentEditorName,
            OpenSource = _model.OpenLine
        })
        {
            ReviewedAt = ReviewTimeOf(kind)
        };
    }

    private string RepositoryRootOf(ReviewResult result)
    {
        if(result.Repository != null && result.Repository.WorkFolder != null)
            return result.Repository.WorkFolder;

        return _folder.FolderPath;
    }

    private string CurrentEditorName()
    {
        return _model.EditorName;
    }

    private ITextClipboard CurrentClipboard()
    {
        return _model.Clipboard;
    }

    /// <summary>
    /// The file on disk that holds a finding's setting: the one of the reviewed repository that the finding names, or, for a
    /// finding that names none, the .editorconfig beside the settings file.
    /// </summary>
    private string SettingFileOf(RuleInfo rule, string repositoryRoot)
    {
        if(rule.FileRule == null)
            return null;

        var source = rule.SettingSource;

        if(source != null)
            return Path.GetFullPath(Path.Combine(repositoryRoot, source.File));

        var folder = Path.GetDirectoryName(_folder.SettingsPath);

        if(folder == null)
            folder = string.Empty;

        return Path.Combine(folder, EditorConfigName);
    }

    /// <summary>
    /// The words that name the version of git a review read the setting a finding names from: the staged changes and a push
    /// are judged by the settings git holds, whose lines need not be those of the files on disk. Empty for a review of the
    /// working folder and for a finding that names no setting of its own.
    /// </summary>
    private static string SettingVersionOf(FileGroupsRequest request, Finding finding)
    {
        if(request.Rules[finding].SettingSource == null)
            return string.Empty;

        switch(request.Kind)
        {
            case ReviewKind.Staged:
                return " in the staged copy";
            case ReviewKind.Push:
                return PushedVersionOf(request.Result, finding);
            default:
                return string.Empty;
        }
    }

    // a push of one change has its commit; otherwise the trees the finding was reported in say where it is
    private static string PushedVersionOf(ReviewResult result, Finding finding)
    {
        if(result.CommitReviewed.Length > 0)
            return " in commit " + ShortId(result.CommitReviewed);

        var trees = result.TreesOf(finding);

        if(trees.Count == 0)
            return " in the pushed version";

        var names = new List<string>(trees.Count);

        foreach(var tree in trees)
        {
            names.Add(ShortId(tree));
        }

        return (names.Count == 1 ? " in tree " : " in trees ") + string.Join(" and ", names);
    }

    private static string ShortId(string id)
    {
        return id.Length <= ShortCommitLength ? id : id.AsSpan(0, ShortCommitLength).ToString();
    }

    /// <summary>
    /// The findings of the result by file, in the order the result has them; the files go into the list given, in the order they
    /// first come.
    /// </summary>
    private static Dictionary<string, List<Finding>> FindingsByFile(ReviewResult result, List<string> files)
    {
        var byFile = new Dictionary<string, List<Finding>>(StringComparer.Ordinal);

        foreach(var finding in result.Findings)
        {
            var file = FileOf(finding);

            if(!byFile.TryGetValue(file, out var findings))
            {
                findings = new List<Finding>();
                byFile.Add(file, findings);
                files.Add(file);
            }

            findings.Add(finding);
        }

        return byFile;
    }

    /// <summary>
    /// Whether the files and the findings that block start open: a review with few findings shows them at once.
    /// </summary>
    private static bool StartsOpen(ReviewResult result)
    {
        return result.Findings.Count <= StartOpenUpTo;
    }

    private static string FileOf(Finding finding)
    {
        if(finding.File == null)
            return ReviewFileRows.NoFileGroup;

        return finding.File;
    }

    private static int CompareGroups(FileGroupViewModel left, FileGroupViewModel right)
    {
        var byTotal = right.Total.CompareTo(left.Total);

        if(byTotal != 0)
            return byTotal;

        return string.CompareOrdinal(left.Path, right.Path);
    }

    private static ReviewFixQueue QueueOf(IFixService fixes)
    {
        if(fixes == null)
            return null;

        return new ReviewFixQueue(fixes);
    }
}