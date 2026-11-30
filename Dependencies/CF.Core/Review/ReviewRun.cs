using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Collects what one review finds and what it could not cover, and turns it into the result.
/// </summary>
internal sealed class ReviewRun
{
    private readonly List<Finding> _findings = new List<Finding>();
    private readonly Dictionary<JudgedKey, List<string>> _findingTrees = new Dictionary<JudgedKey, List<string>>();
    private readonly List<Finding> _pending = new List<Finding>();
    private readonly List<ExemptedFinding> _exempted = new List<ExemptedFinding>();
    private readonly ExemptionFilter _exemptions = new ExemptionFilter();
    private readonly List<Coverage> _coverage = new List<Coverage>();
    private readonly List<string> _notes = new List<string>();
    private readonly List<string> _sharedNotes = new List<string>();
    private readonly List<string> _skipped = new List<string>();
    private readonly List<string> _advice = new List<string>();
    private readonly HashSet<string> _stoppedByBuild = new HashSet<string>(StringComparer.Ordinal);
    private bool _uncommittedWork;
    private int _judgedAsGitHolds;

    public ReviewRun(bool quick = false, bool reviewsFolder = false, bool reviewsChange = false)
    {
        Quick = quick;
        ReviewsFolder = reviewsFolder;
        ReviewsChangeWithoutBuild = reviewsChange;
        if(quick)
        {
            _skipped.Add("Quick review left out the build, .editorconfig diagnostics, the compiler's warnings, project and solution files, whether a const field is needed as a constant, and structure rules.");
        }
        else if(reviewsFolder)
        {
            _skipped.Add("This review made no build: it left out the .editorconfig diagnostics, the compiler's errors and warnings, the rules that read a project's build settings, and the structure rules.");
        }
        else if(reviewsChange)
        {
            _skipped.Add("This review made no build: it left out the .editorconfig diagnostics, the compiler's errors and warnings, the rules that read a project's build settings, the structure rules, and whether a const field is needed as a constant.");
        }
    }

    /// <summary>Whether the person or the hook asked for a quick review.</summary>
    public bool Quick { get; }

    /// <summary>Whether this is the review of a whole folder on command, which judges the files of the working folder.</summary>
    public bool ReviewsFolder { get; }

    /// <summary>
    /// Whether this is the review of a change that makes no build (the staged changes, a range of commits, a push): it judges the
    /// files of the working folder, or what git holds for the ones the working folder holds in another version.
    /// </summary>
    public bool ReviewsChangeWithoutBuild { get; }

    /// <summary>Whether the review makes no build: a quick review, the review of a whole folder and the review of a change that makes no build.</summary>
    public bool WithoutBuild
    {
        get { return Quick || ReviewsFolder || ReviewsChangeWithoutBuild; }
    }

    public bool RanBuild { get; set; }

    public string Tree { get; set; }

    private readonly Dictionary<SourceKey, string> _sources = new Dictionary<SourceKey, string>();
    private readonly Dictionary<Finding, string> _reportedTrees = new Dictionary<Finding, string>();
    private readonly Dictionary<Finding, ReviewedRule> _rules = new Dictionary<Finding, ReviewedRule>();
    private readonly HashSet<FindingKey> _pendingKeys = new HashSet<FindingKey>();
    private readonly Dictionary<JudgedKey, int> _findingPositions = new Dictionary<JudgedKey, int>();
    private readonly HashSet<CoverageKey> _coverageKeys = new HashSet<CoverageKey>();
    private readonly Dictionary<FindingKey, StructureBreach> _structureBreaches = new Dictionary<FindingKey, StructureBreach>();
    private bool _judgedStructure;
    private bool _missedStructure;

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

    public void AddStructureFinding(StructureViolation violation)
    {
        var finding = StructureFindings.Create(violation);
        var use = violation.Use;
        var breach = new StructureBreach
        {
            FromModule = violation.FromModule,
            ToModule = violation.ToModule,
            Member = use.Member,
            UsedType = use.UsedType,
            File = use.File,
            Line = violation.Place.Line
        };

        _structureBreaches.TryAdd(KeyOf(finding), breach);
        if(_pendingKeys.Add(KeyOf(finding)))
            _pending.Add(finding);
    }

    public void MarkStructureJudged()
    {
        _judgedStructure = true;
    }

    public void MarkStructureIncomplete()
    {
        _missedStructure = true;
    }

    public StructureJudgment StructureJudgedAt(DateTimeOffset endedAt, string folder)
    {
        if(!_judgedStructure || _missedStructure)
            return null;

        var breaches = new List<StructureBreach>();

        foreach(var finding in _findings)
        {
            if(finding.Source == FindingSource.StructureRule && _structureBreaches.TryGetValue(KeyOf(finding), out var breach))
                breaches.Add(breach);
        }

        return new StructureJudgment(endedAt, folder, breaches);
    }

    public void ApplyPolicies(Strictness strictness, Func<Finding, IReadOnlyList<SourceExemption>> readSource = null,
        IReadOnlyList<RuleDefinition> activeRules = null, Func<IReadOnlyList<FileRule>> readFileRules = null)
    {
        var kept = new List<Finding>();
        var coveredDiagnostics = new HashSet<DiagnosticPlace>();

        foreach(var finding in _pending)
        {
            var exempted = _exemptions.Match(finding, readSource);

            if(exempted != null)
            {
                _exempted.Add(exempted);
                continue;
            }

            kept.Add(finding);
            if(finding.CoveredRuleId != null && finding.File != null && finding.Line.HasValue)
            {
                var message = finding.CoveredMessage;

                coveredDiagnostics.Add(new DiagnosticPlace
                {
                    RuleId = finding.CoveredRuleId,
                    File = PlaceFile(finding.File),
                    Line = finding.Line.Value,
                    Column = NormalizedColumn(finding.Column),
                    Message = message == null ? string.Empty : message
                });
            }
        }

        var fileRules = (IReadOnlyList<FileRule>)null;

        foreach(var finding in kept)
        {
            if(IsCoveredDiagnostic(finding, coveredDiagnostics))
                continue;

            var teamRule = finding.Source == FindingSource.CodeRule ? FindTeamRule(activeRules, finding.RuleId) : null;

            if(finding.Source == FindingSource.EditorConfig && fileRules == null)
            {
                fileRules = readFileRules == null ? null : readFileRules();

                if(fileRules == null)
                    fileRules = Array.Empty<FileRule>();
            }

            var fileRule = finding.Source == FindingSource.EditorConfig ? FindFileRule(fileRules, finding.RuleId) : null;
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

    private static bool IsCoveredDiagnostic(Finding finding, HashSet<DiagnosticPlace> coveredDiagnostics)
    {
        if(coveredDiagnostics.Count == 0)
            return false;

        if(finding.Source != FindingSource.Compiler && finding.Source != FindingSource.EditorConfig)
            return false;

        if(finding.File == null || !finding.Line.HasValue)
            return false;

        return coveredDiagnostics.Contains(new DiagnosticPlace
        {
            RuleId = finding.RuleId,
            File = PlaceFile(finding.File),
            Line = finding.Line.Value,
            Column = NormalizedColumn(finding.Column),
            Message = finding.Message
        });
    }

    /// <summary>
    /// A file path as a key for matching diagnostics: letter case does not tell two files apart where the file system
    /// ignores it, so the compiler's path and the repository's path of one file match.
    /// </summary>
    private static string PlaceFile(string file)
    {
        var path = file.Replace('\\', '/');

        return OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? path.ToUpperInvariant() : path;
    }

    private static int NormalizedColumn(int? column)
    {
        return column.HasValue ? Math.Max(column.Value, 1) : 0;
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
        if(_coverageKeys.Add(new CoverageKey(entry.What, entry.Status, entry.Reason, entry.Kind)))
            _coverage.Add(entry);
    }

    public void MarkUncommittedWork()
    {
        _uncommittedWork = true;
    }

    public void RememberSource(ILanguage language, CodeFile file, IReadOnlyList<LineRange> changedLines)
    {
        _sources[new SourceKey(Tree, file.Path)] = file.Content;
        AddFindings(_exemptions.Remember(language, file, changedLines));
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
    /// Reports a rule as not run because a build fails, and counts it for the advice at the end of the summary.
    /// </summary>
    /// <param name="ruleId">The rule that was not run.</param>
    /// <param name="reason">Why, as <see cref="FailedBuildReason"/> words it.</param>
    public void AddNotRunForFailedBuild(string ruleId, string reason)
    {
        AddNotRun(ruleId, reason);
        _stoppedByBuild.Add(ruleId);
    }

    /// <summary>
    /// How many rules this review did not run.
    /// </summary>
    public int CountNotRun()
    {
        return _skipped.Count;
    }

    /// <summary>
    /// A sentence for the end of the summary, on what the person can do about what the review could not do.
    /// </summary>
    public void AddAdvice(string sentence)
    {
        _advice.Add(sentence);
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
        var judgment = reviewed.Judgment;
        var repository = reviewed.Repository;
        var onlyChange = reviewed.OnlyChange;
        var remoteAddress = reviewed.RemoteAddress;

        ApplyPolicies(Strictness.Standard);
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
            Coverage = _coverage,
            Skipped = _skipped,
            Summary = Summarize(true),
            Duration = duration,
            SharedRuleNotes = _sharedNotes.GetRange(0, _sharedNotes.Count),
            SummaryAfterSharedNotes = Summarize(false),
            ReviewedRules = _rules,
            IsQuick = Quick,
            MadeNoBuild = WithoutBuild,
            ReportedTrees = _reportedTrees,
            ReviewedSources = sources,
            StructureJudgment = judgment,
            LeavesOutUncommittedWork = _uncommittedWork,
            ExemptedFindings = _exempted,
            Repository = repository,
            TreeReviewed = onlyChange == null || onlyChange.Tree == null ? string.Empty : onlyChange.Tree,
            BaseTreeReviewed = onlyChange == null || onlyChange.BeforeTree == null ? string.Empty : onlyChange.BeforeTree,
            CommitReviewed = onlyChange == null || onlyChange.Commit == null ? string.Empty : onlyChange.Commit,
            RemoteAddress = remoteAddress,
            FindingTrees = CollectFindingTrees()
        };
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

        if(_stoppedByBuild.Count > 0)
            summary += $" The build fails, so {DescribeStoppedRules()} not run: fix the build first, then review again.";

        notes.Add(summary);
        notes.AddRange(_advice);

        return string.Join(" ", notes);
    }

    private string DescribeStoppedRules()
    {
        return _stoppedByBuild.Count == 1 ? "1 rule that needs it was" : $"{_stoppedByBuild.Count} rules that need it were";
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
        var builds = new List<Coverage>();
        var parts = new List<string>();

        foreach(var entry in _coverage)
        {
            if(entry.Kind == CoverageKind.File)
                files.Add(entry);

            if(entry.Kind == CoverageKind.Build)
                builds.Add(entry);
        }

        if(files.Count > 0 || builds.Count == 0)
            parts.Add($"{CountReviewed(files)} of {files.Count} files reviewed");

        if(builds.Count > 0)
            parts.Add($"{CountReviewed(builds)} of {builds.Count} builds checked");

        return string.Join(", ", parts);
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