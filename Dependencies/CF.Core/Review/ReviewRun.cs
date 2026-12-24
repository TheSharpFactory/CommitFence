using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Collects what one review finds and what it could not cover, and turns it into the result.
/// </summary>
internal sealed class ReviewRun
{
    /// <summary>What the summary of an unstaged review says when it had nothing to review.</summary>
    public static string NothingUnstagedNote { get; } = "No unstaged change to review.";

    private readonly List<Finding> _findings = new List<Finding>();
    private readonly Dictionary<JudgedKey, List<string>> _findingTrees = new Dictionary<JudgedKey, List<string>>();
    private readonly List<Finding> _pending = new List<Finding>();
    private readonly List<ExemptedFinding> _exempted = new List<ExemptedFinding>();
    private readonly ExemptionFilter _exemptions = new ExemptionFilter();
    private readonly List<Coverage> _coverage = new List<Coverage>();
    private readonly List<string> _notes = new List<string>();
    private readonly List<string> _sharedNotes = new List<string>();
    private readonly List<string> _skipped = new List<string>();
    private readonly Dictionary<string, ProjectContexts> _projects = new Dictionary<string, ProjectContexts>(StringComparer.Ordinal);
    private readonly HashSet<string> _addedPaths = new HashSet<string>(StringComparer.Ordinal);
    private int _judgedAsGitHolds;

    public ReviewRun(bool quick = false, bool reviewsFolder = false)
    {
        Quick = quick;
        ReviewsFolder = reviewsFolder;
    }

    /// <summary>Whether the person or the hook asked for a quick review.</summary>
    public bool Quick { get; }

    /// <summary>Whether this is the review of a whole folder on command, which judges the files of the working folder.</summary>
    public bool ReviewsFolder { get; }

    /// <summary>
    /// What the review was asked to look at, carried into its result; null for a review of named files. For
    /// <see cref="ScopeKind.Unstaged" /> the result names no tree and no commit, whatever change it was given.
    /// </summary>
    public ScopeKind? Scope { get; init; }

    public string Tree { get; set; }

    /// <summary>
    /// Where the files that say how a project is built are read for the change under review: git's tree when it is one, null
    /// for the working folder.
    /// </summary>
    public IProjectFileStore ProjectStore { get; set; }

    /// <summary>
    /// The projects of this review's files in a language, from the store of the change under review: the same for the whole
    /// of one store, so that each folder is listed and each project read at most once.
    /// </summary>
    /// <param name="language">The language whose project files are looked for.</param>
    /// <param name="analysis">The analysis that reads the projects.</param>
    /// <param name="fileSystem">What lists the working folder, when the projects are read from it.</param>
    /// <returns>The projects of this review for the language and the store.</returns>
    public ProjectContexts ProjectsOf(ILanguage language, ICodeAnalysis analysis, IFileSystem fileSystem)
    {
        var store = ProjectStore == null ? new WorkFolderFileStore(fileSystem) : ProjectStore;
        var key = language.Id + "|" + store.Key;

        if(_projects.TryGetValue(key, out var found))
            return found;

        var created = new ProjectContexts(new ProjectFolders(store, language.Toolchain), analysis) { Store = store };

        _projects.Add(key, created);

        return created;
    }

    /// <summary>
    /// The notes of a project, each said once in the review: what the reading of the project could not tell. The review is
    /// not incomplete for them.
    /// </summary>
    /// <param name="notes">The notes.</param>
    /// <param name="repositoryFolder">The full path of the repository's folder: a file under it is named by its path in the repository.</param>
    public void AddProjectNotes(IReadOnlyList<ProjectNote> notes, string repositoryFolder)
    {
        foreach(var line in ProjectNoteText.Of(notes, repositoryFolder))
        {
            AddNote(line);
        }
    }

    private readonly Dictionary<SourceKey, string> _sources = new Dictionary<SourceKey, string>();
    private readonly Dictionary<Finding, string> _reportedTrees = new Dictionary<Finding, string>();
    private readonly Dictionary<Finding, ReviewedRule> _rules = new Dictionary<Finding, ReviewedRule>();
    private readonly HashSet<FindingKey> _pendingKeys = new HashSet<FindingKey>();
    private readonly Dictionary<JudgedKey, int> _findingPositions = new Dictionary<JudgedKey, int>();
    private readonly HashSet<CoverageKey> _coverageKeys = new HashSet<CoverageKey>();

    public void AddFindings(IEnumerable<Finding> findings)
    {
        var ordered = new List<Finding>(findings);

        StableSort.Sort(ordered, CompareFindings);

        foreach(var finding in ordered)
        {
            if(_pendingKeys.Add(KeyOf(finding)))
                _pending.Add(finding);
        }
    }

    private static int CompareFindings(Finding left, Finding right)
    {
        var byLine = Nullable.Compare(left.Line, right.Line);

        if(byLine != 0)
            return byLine;

        var byColumn = Nullable.Compare(left.Column, right.Column);

        if(byColumn != 0)
            return byColumn;

        return string.CompareOrdinal(left.RuleId, right.RuleId);
    }

    public void ApplyPolicies(Strictness strictness, Func<Finding, IReadOnlyList<SourceExemption>> readSource = null,
        IReadOnlyList<RuleDefinition> activeRules = null, Func<IReadOnlyList<FileRule>> readFileRules = null)
    {
        var kept = new List<Finding>();

        foreach(var finding in _pending)
        {
            var exempted = _exemptions.Match(finding, readSource);

            if(exempted != null)
            {
                _exempted.Add(exempted);
                continue;
            }

            kept.Add(finding);
        }

        var fileRules = (IReadOnlyList<FileRule>)null;

        foreach(var finding in kept)
        {
            var teamRule = finding.Source == FindingSource.CodeRule ? FindTeamRule(activeRules, finding.RuleId) : null;

            var isFromFile = finding.Source == FindingSource.EditorConfig;
            var resolved = isFromFile ? finding.ResolvedFileRule : null;

            // the repository's rules are listed, at most once, only for a finding that brings no rule of its own
            if(isFromFile && resolved == null && fileRules == null)
            {
                fileRules = readFileRules == null ? null : readFileRules();

                if(fileRules == null)
                    fileRules = Array.Empty<FileRule>();
            }

            var fileRule = (FileRule)null;

            if(resolved != null)
            {
                fileRule = resolved.UnderStrictness(strictness);
            }
            else if(isFromFile)
            {
                fileRule = FindFileRule(fileRules, finding.RuleId);
            }

            var reviewedRule = teamRule != null || fileRule != null ? new ReviewedRule(teamRule, fileRule) : null;
            var judged = AddUnderStrictness(finding, strictness, reviewedRule);

            if(judged != null && reviewedRule != null)
                _rules[judged] = reviewedRule;
        }

        _pending.Clear();
        _pendingKeys.Clear();
        _exemptions.Clear();
    }

    private static RuleDefinition FindTeamRule(IReadOnlyList<RuleDefinition> rules, string ruleId)
    {
        if(rules == null)
            return null;

        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Id, ruleId) == 0)
                return rule;
        }

        return null;
    }

    private static FileRule FindFileRule(IReadOnlyList<FileRule> rules, string ruleId)
    {
        foreach(var rule in rules)
        {
            // EditorConfig rule IDs are case-insensitive.
            if(string.Equals(rule.Id, ruleId, StringComparison.OrdinalIgnoreCase))
                return rule;
        }

        return null;
    }

    private Finding AddUnderStrictness(Finding finding, Strictness strictness, ReviewedRule rule)
    {
        var effect = StrictnessEffect(finding, strictness);

        if(!effect.HasValue)
            return null;

        var judged = effect == finding.Severity ? finding : finding.WithSeverity(effect.Value);
        var key = new JudgedKey(KeyOf(finding), QuotedLine(finding), RuleFingerprint.Of(rule));

        if(Tree != null && finding.Source == FindingSource.EditorConfig)
            RememberTree(key, Tree);

        if(!_findingPositions.TryAdd(key, _findings.Count))
        {
            var previous = _findings[_findingPositions[key]];

            if(judged.Severity != Severity.Block || previous.Severity == Severity.Block)
                return null;

            _reportedTrees.Remove(previous);
            _rules.Remove(previous);
            _findings[_findingPositions[key]] = judged;
        }
        else
        {
            _findings.Add(judged);
        }

        _reportedTrees[judged] = Tree;
        return judged;
    }

    private void RememberTree(JudgedKey key, string tree)
    {
        if(!_findingTrees.TryGetValue(key, out var trees))
        {
            trees = new List<string>();
            _findingTrees.Add(key, trees);
        }

        if(!trees.Contains(tree))
            trees.Add(tree);
    }

    private static Severity? StrictnessEffect(Finding finding, Strictness strictness)
    {
        if(finding.Source != FindingSource.EditorConfig || finding.FileSeverity == null)
            return finding.Severity;

        return strictness.EffectOf(finding.FileSeverity);
    }

    /// <summary>
    /// The text of the line the finding points at, in the tree under review; nothing when that source was not read.
    /// </summary>
    private string QuotedLine(Finding finding)
    {
        if(finding.File == null || !finding.Line.HasValue || !_sources.TryGetValue(new SourceKey(Tree, finding.File), out var text))
            return null;

        var remaining = text.AsSpan();
        var line = finding.Line.Value;

        if(line < 1)
            return null;

        for(var i = 1; i < line; i++)
        {
            var newline = remaining.IndexOf('\n');

            if(newline < 0)
                return null;

            remaining = remaining.Slice(newline + 1);
        }

        var end = remaining.IndexOf('\n');

        if(end >= 0)
            remaining = remaining.Slice(0, end);

        return remaining.TrimEnd('\r').ToString();
    }

    private static FindingKey KeyOf(Finding finding)
    {
        return new FindingKey(finding);
    }

    public void AddCoverage(string what, CoverageStatus status, string reason)
    {
        AddCoverage(new Coverage(what, status, reason));
    }

    public void AddCoverage(Coverage entry)
    {
        if(_coverageKeys.Add(new CoverageKey(entry)))
            _coverage.Add(entry);
    }

    public void RememberSource(ILanguage language, CodeFile file, IReadOnlyList<LineRange> changedLines)
    {
        _sources[new SourceKey(Tree, file.Path)] = file.Content;
        AddFindings(_exemptions.Remember(language, file, changedLines));
    }

    /// <summary>
    /// Records the files a confirmed discovery of unstaged changes found added, so that the result can say which of its files
    /// are new. Only the discovery's <see cref="ChangeStatus.Added" /> entries count; nothing is inferred from coverage or
    /// from a missing revision. A failed discovery holds no file and records nothing.
    /// </summary>
    /// <param name="confirmed">The discovery the review confirmed after it captured the working text.</param>
    /// <exception cref="InvalidOperationException">The run does not review unstaged changes.</exception>
    public void RecordAddedFiles(UnstagedChangeList confirmed)
    {
        if(!Scope.HasValue || Scope.Value != ScopeKind.Unstaged)
            throw new InvalidOperationException("Only a review of unstaged changes records added files.");

        foreach(var file in confirmed.Files)
        {
            if(file.Status == ChangeStatus.Added)
                _addedPaths.Add(file.Path);
        }
    }

    public void AddNote(string note)
    {
        if(!_notes.Contains(note))
            _notes.Add(note);
    }

    /// <summary>
    /// Counts one more file judged from the text git holds for it, because the working folder holds another version, and
    /// keeps the one note that says so up to date. The review is not incomplete for it.
    /// </summary>
    public void NoteFileJudgedAsGitHolds()
    {
        var previous = _judgedAsGitHolds == 0 ? null : DescribeFilesJudgedAsGitHolds(_judgedAsGitHolds);

        _judgedAsGitHolds++;

        var note = DescribeFilesJudgedAsGitHolds(_judgedAsGitHolds);
        var position = previous == null ? -1 : _notes.IndexOf(previous);

        if(position < 0)
        {
            AddNote(note);
        }
        else
        {
            _notes[position] = note;
        }
    }

    private static string DescribeFilesJudgedAsGitHolds(int count)
    {
        if(count == 1)
            return "1 file was judged as git holds it, because the working folder holds another version; the rules that read a file's name or folder were not judged for it.";

        return $"{count} files were judged as git holds them, because the working folder holds another version; the rules that read a file's name or folder were not judged for them.";
    }

    /// <summary>
    /// A note on the shared rule files the review read: part of the summary like any note, and kept apart so that the plain
    /// report can say it before any finding.
    /// </summary>
    public void AddSharedNote(string note)
    {
        AddNote(note);
        if(!_sharedNotes.Contains(note))
            _sharedNotes.Add(note);
    }

    public void AddNotRun(string ruleId, string reason)
    {
        var sentence = $"{ruleId} was not run: {reason}";

        if(!_skipped.Contains(sentence))
            _skipped.Add(sentence);

        AddCoverage(new Coverage(Coverage.RuleNamePrefix + ruleId, CoverageStatus.Skipped, reason, CoverageKind.Rule));
    }

    /// <summary>
    /// The result of a review of named files, outside any repository.
    /// </summary>
    public ReviewResult ToResult(TimeSpan duration)
    {
        return ToResult(duration, new ReviewedRepository());
    }

    /// <summary>
    /// The result of a review of a repository, with what is known of the repository and its structure.
    /// </summary>
    public ReviewResult ToResult(TimeSpan duration, ReviewedRepository reviewed)
    {
        var repository = reviewed.Repository;
        var workingCopy = Scope.HasValue && Scope.Value == ScopeKind.Unstaged;
        var onlyChange = workingCopy ? null : reviewed.OnlyChange;
        var remoteAddress = reviewed.RemoteAddress;

        ApplyPolicies(Strictness.Standard);

        if(workingCopy && HasNothingReviewed())
            AddNote(NothingUnstagedNote);

        var outcome = DecideOutcome();
        var sources = new Dictionary<SourceKey, string>();

        foreach(var finding in _findings)
        {
            if(finding.File == null)
                continue;

            var key = new SourceKey(_reportedTrees[finding], finding.File);

            if(_sources.TryGetValue(key, out var text))
                sources[key] = text;
        }

        return new ReviewResult
        {
            Outcome = outcome,
            Findings = _findings,
            Scope = Scope,
            Coverage = _coverage,
            Skipped = _skipped,
            Summary = Summarize(true),
            Duration = duration,
            SharedRuleNotes = _sharedNotes.GetRange(0, _sharedNotes.Count),
            SummaryAfterSharedNotes = Summarize(false),
            ReviewedRules = _rules,
            IsQuick = Quick,
            ReportedTrees = _reportedTrees,
            ReviewedSources = sources,
            ExemptedFindings = _exempted,
            Repository = repository,
            TreeReviewed = onlyChange == null || onlyChange.Tree == null ? string.Empty : onlyChange.Tree,
            BaseTreeReviewed = onlyChange == null || onlyChange.BeforeTree == null ? string.Empty : onlyChange.BeforeTree,
            CommitReviewed = onlyChange == null || onlyChange.Commit == null ? string.Empty : onlyChange.Commit,
            RemoteAddress = remoteAddress,
            FindingTrees = CollectFindingTrees(),
            AddedPaths = _addedPaths.ToFrozenSet(StringComparer.Ordinal)
        };
    }

    private bool HasNothingReviewed()
    {
        return _coverage.Count == 0 && _findings.Count == 0 && _exempted.Count == 0;
    }

    private Dictionary<Finding, IReadOnlyList<string>> CollectFindingTrees()
    {
        var findingTrees = new Dictionary<Finding, IReadOnlyList<string>>();

        foreach(var entry in _findingTrees)
        {
            findingTrees.Add(_findings[_findingPositions[entry.Key]], entry.Value);
        }

        return findingTrees;
    }

    private ReviewOutcome DecideOutcome()
    {
        foreach(var finding in _findings)
        {
            if(finding.Severity == Severity.Block)
                return ReviewOutcome.Blocked;
        }

        if(CountNotReviewed() > 0)
            return ReviewOutcome.Incomplete;

        return _findings.Count > 0 ? ReviewOutcome.Warned : ReviewOutcome.Clean;
    }

    private int CountNotReviewed()
    {
        return _coverage.Count - CountReviewed(_coverage);
    }

    private string Summarize(bool withSharedNotes)
    {
        var notes = new List<string>();

        foreach(var note in _notes)
        {
            if(withSharedNotes || !_sharedNotes.Contains(note))
                notes.Add(note);
        }

        if(_coverage.Count == 0 && _notes.Count > 0 && _exempted.Count == 0)
            return string.Join(" ", notes);

        var blocking = CountBlocking();
        var warnings = _findings.Count - blocking;
        var notReviewed = CountNotReviewed();
        var summary = $"{DescribeCoverage()}: {blocking} blocking, {warnings} warning.";

        if(_exempted.Count > 0)
            summary += $" {_exempted.Count} {(_exempted.Count == 1 ? "finding" : "findings")} set aside by an allow comment.";

        if(notReviewed > 0)
            summary += $" {notReviewed} could not be reviewed, so the review is incomplete.";

        notes.Add(summary);

        return string.Join(" ", notes);
    }

    private int CountBlocking()
    {
        var count = 0;

        foreach(var finding in _findings)
        {
            if(finding.Severity == Severity.Block)
                count++;
        }

        return count;
    }

    private string DescribeCoverage()
    {
        var files = new List<Coverage>();

        foreach(var entry in _coverage)
        {
            if(entry.Kind == CoverageKind.File)
                files.Add(entry);
        }

        return $"{CountReviewed(files)} of {files.Count} files reviewed";
    }

    private static int CountReviewed(IReadOnlyList<Coverage> entries)
    {
        var count = 0;

        foreach(var entry in entries)
        {
            if(entry.Status == CoverageStatus.Reviewed)
                count++;
        }

        return count;
    }
}