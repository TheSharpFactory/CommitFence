using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Prompts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// One finding under its file: the header (the effect, the message, the rule and its title, the line), and, when it is open,
/// what the rule is to this push, its sentence, the lines around it and the way to the rule.
/// </summary>
internal sealed partial class FindingViewModel : ReviewListItemViewModel
{
    private readonly FileRulePlace _place;
    private readonly CodeOrigin _origin;
    private readonly string _settingFile;
    private readonly Finding _finding;
    private readonly IEnumerable<Finding> _fileFindings;
    private readonly RuleInfo _rule;
    private readonly string _promptContent;
    private readonly Action<string> _openRule;
    private readonly Func<Task<FixAnswer>> _prepare;
    private readonly ReviewFixQueue _fixes;
    private readonly ScopeKind? _scope;
    private bool _copyNotReviewed;

    public event Action<FindingViewModel, Fix> FixFinished;

    public Task Preparation { get; private set; }

    private string SettingVersion { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFix), nameof(HasDiff), nameof(HasByteChanges), nameof(HasChanges), nameof(HasCode), nameof(OffersFix), nameof(ShowsFixButton), nameof(ShowsNoFix), nameof(ReachText), nameof(ByteChangesText), nameof(ChangesText))]
    [NotifyCanExecuteChangedFor(nameof(ApplyFixCommand))]
    public partial Fix Preview { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsNoFix), nameof(ShowsFixButton), nameof(FixButtonText))]
    public partial bool IsPreparing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDiff))]
    public partial IReadOnlyList<FixDiffLine> Difference { get; private set; } = Array.Empty<FixDiffLine>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreparationProblem), nameof(ShowsNoFix))]
    public partial string PreparationProblem { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFixNotice), nameof(FixNoticeText), nameof(IsExcerptStale), nameof(HasFix), nameof(HasDiff), nameof(HasByteChanges), nameof(HasChanges), nameof(HasCode), nameof(OffersFix), nameof(ShowsFixButton), nameof(ShowsNoFix))]
    [NotifyCanExecuteChangedFor(nameof(ApplyFixCommand))]
    public partial FixApplied ApplyFailure { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFix), nameof(HasDiff), nameof(HasByteChanges), nameof(HasChanges), nameof(HasCode), nameof(ShowsNoFix), nameof(OffersFix), nameof(ShowsFixButton), nameof(HasPreparationProblem), nameof(HasFixNotice), nameof(FixNoticeText), nameof(IsExcerptStale))]
    [NotifyCanExecuteChangedFor(nameof(ApplyFixCommand))]
    public partial bool FileChanged { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectWord), nameof(ShowsBlock), nameof(ShowsWarn), nameof(SpokenName), nameof(HasFix), nameof(HasDiff), nameof(HasByteChanges), nameof(HasChanges), nameof(HasCode), nameof(OffersFix), nameof(ShowsFixButton), nameof(ShowsNoFix))]
    [NotifyCanExecuteChangedFor(nameof(ApplyFixCommand))]
    public partial bool IsFixed { get; private set; }

    /// <summary>
    /// A rerun of the unstaged changes is under way while this finding's result stays on the page: its copy button and its fix wait
    /// for the run to end.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyFixCommand))]
    public partial bool IsPausedForRerun { get; set; }

    public bool HasFix
    {
        get { return Preview != null && !IsExcerptStale && !IsFixed; }
    }

    public bool HasDiff
    {
        get { return HasFix && Difference.Count > 0; }
    }

    public bool HasByteChanges
    {
        get { return HasFix && ByteChangesText.Length > 0; }
    }

    public bool HasChanges
    {
        get { return HasFix && ChangesText.Length > 0; }
    }

    public bool OffersFix
    {
        get { return HasFix && ApplyFailure == null; }
    }

    public bool ShowsFixButton
    {
        get { return IsPreparing || OffersFix; }
    }

    public string FixButtonText
    {
        get { return IsPreparing ? "Preparing a fix" : "Apply fix"; }
    }

    public bool ShowsNoFix
    {
        get { return !IsPreparing && !HasFix && !HasPreparationProblem && !HasFixNotice && !IsFixed; }
    }

    public bool HasPreparationProblem
    {
        get { return PreparationProblem != null && !FileChanged; }
    }

    public bool IsExcerptStale
    {
        get { return FileChanged || (ApplyFailure != null && ApplyFailure.FileChanged); }
    }

    public bool HasFixNotice
    {
        get { return FileChanged || ApplyFailure != null; }
    }

    public string FixNoticeText
    {
        get
        {
            if(FileChanged)
                return _copyNotReviewed ? CopyNotReviewedText() : "A fix changed this file after the review. Review again to prepare a fix for this finding.";

            var failure = ApplyFailure;

            if(failure == null)
                return string.Empty;

            if(failure.FileChanged)
                return "Nothing was written to your file: it changed after the fix was prepared.";

            var reason = failure.Reason;

            if(reason == null)
                return string.Empty;

            return $"Nothing was written to your file: {reason.Trim().TrimEnd('.')}.";
        }
    }

    /// <summary>
    /// Why no fix is offered when the copy on disk, which a fix is made from, is not the copy the review read, and how to get one.
    /// </summary>
    private string CopyNotReviewedText()
    {
        if(IsStagedReview)
            return "Your copy on disk is not the staged copy this review read. Stage it and review again to prepare a fix for this finding.";

        if(IsFolderReview)
            return "Your copy on disk changed after the review. Review again to prepare a fix for this finding.";

        return "Your copy on disk is not the committed copy this review read. Commit it and review again to prepare a fix for this finding.";
    }

    public string ReachText
    {
        get { return Preview == null ? string.Empty : Preview.DescribeReach(IsFolderReview); }
    }

    public string ByteChangesText
    {
        get
        {
            var changes = Preview == null ? null : Preview.ByteChanges;

            return changes == null ? string.Empty : changes;
        }
    }

    public string ChangesText
    {
        get { return Preview == null ? string.Empty : string.Join('\n', Preview.Changes); }
    }

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCode))]
    public partial IReadOnlyList<CodeLineViewModel> Lines { get; set; } = new List<CodeLineViewModel>();

    public FindingViewModel(FindingParts parts)
    {
        _finding = parts.Finding;
        _rule = parts.Rule;
        _promptContent = parts.Content;
        Copy = new CopyButtonViewModel(new CopyButtonParts
        {
            Label = "Copy as a prompt",
            Text = PromptText,
            Clipboard = parts.Clipboard
        });
        IsFolderReview = parts.IsFolderReview;
        _scope = parts.Scope;
        _fileFindings = parts.FileFindings;
        _origin = parts.Origin;
        _settingFile = parts.SettingFile;
        SettingVersion = parts.SettingVersion;
        if(_finding.Source == FindingSource.EditorConfig && _finding.File != null && _rule.FileRule != null)
            _place = _rule.FileRule.ForPath(_finding.File);
        _openRule = parts.OpenRule;
        _fixes = parts.Fixes;
        _prepare = parts.Prepare;
        Source = new FindingSourceViewModel(parts, BuildLines);
        IsOpen = parts.StartsOpen;
    }

    /// <summary>
    /// The button that puts the prompt for this finding on the clipboard.
    /// </summary>
    public CopyButtonViewModel Copy { get; }

    /// <summary>
    /// The prompt for this finding, worded for what the result says the review looked at; the wording of a push when it does not say.
    /// </summary>
    private string PromptText()
    {
        return AgentPrompt.ForFinding(_finding, _rule.Prompt, _promptContent, _scope);
    }

    public bool IsBlock
    {
        get
        {
            return _finding.Severity == Severity.Block;
        }
    }

    public bool ShowsBlock
    {
        get { return !IsFixed && IsBlock; }
    }

    public bool ShowsWarn
    {
        get { return !IsFixed && !IsBlock; }
    }

    public string EffectWord
    {
        get { return IsFixed ? "Fixed" : ReviewEffectWord(_finding.Severity, IsFolderReview); }
    }

    public static string ReviewEffectWord(Severity severity, bool isFolderReview)
    {
        if(isFolderReview)
            return severity == Severity.Block ? "Would block" : "Would warn";

        return severity == Severity.Block ? "Blocks" : "Warns";
    }

    /// <summary>
    /// A finding of a folder review was already in the code: it says what it would do to a push, and stops none.
    /// </summary>
    public bool IsFolderReview { get; }

    /// <summary>
    /// A finding of a review of the staged changes counts like a folder review: nothing is pushed yet. It says what it would do to the
    /// push once the changes are committed.
    /// </summary>
    public bool IsStagedReview { get; init; }

    /// <summary>
    /// A finding of a review of the unstaged changes counts like a folder review, and says what it does to this review: nothing is
    /// staged, committed or pushed yet.
    /// </summary>
    public bool IsUnstagedReview { get; init; }

    /// <summary>
    /// Why the team has the rule, for a team rule that gives a reason: the first line of the open finding.
    /// </summary>
    public string WhyText
    {
        get { return _rule.Why; }
    }

    public bool HasWhy
    {
        get { return _rule.Why.Length > 0; }
    }

    /// <summary>
    /// The column of the effect: 76 wide in a review of a push, 100 in a review of a folder.
    /// </summary>
    public double EffectWidth
    {
        get
        {
            return IsFolderReview ? 100 : 76;
        }
    }

    public string Message
    {
        get
        {
            return _finding.Message;
        }
    }

    public string RuleId
    {
        get
        {
            return _finding.RuleId;
        }
    }

    public string Title
    {
        get
        {
            return _rule.Title;
        }
    }

    /// <summary>
    /// The title is left out when the message is the title.
    /// </summary>
    public bool HasTitle
    {
        get
        {
            return _rule.Title.Length > 0 && !string.Equals(_rule.Title.TrimEnd('.'), _finding.Message.TrimEnd('.'), StringComparison.OrdinalIgnoreCase);
        }
    }

    public int? Line
    {
        get
        {
            return _finding.Line;
        }
    }

    public string LineText
    {
        get
        {
            return !_finding.Line.HasValue ? string.Empty : "line " + _finding.Line.Value;
        }
    }

    public bool HasLine
    {
        get
        {
            return _finding.Line.HasValue;
        }
    }

    /// <summary>
    /// Where the rule comes from and what it does to this push.
    /// </summary>
    public string SourceLine
    {
        get
        {
            return SourcePrefix + SourceScope + SourceSuffix;
        }
    }

    public string SourcePrefix
    {
        get { return _place != null ? _rule.Origin + SettingVersion + ", set for " : _rule.Origin; }
    }

    public string SourceScope
    {
        get { return _place != null && _rule.FileRule != null ? _rule.FileRule.Scope(_place) : string.Empty; }
    }

    public bool IsScoped
    {
        get { return _place != null && (_rule.SettingSource != null || _place != _rule.FileRule.Main); }
    }

    public string SourceSuffix
    {
        get
        {
            var line = _place == null ? string.Empty : $" on line {_place.Line}";

            if(IsUnstagedReview)
                return line + (IsBlock ? ", where it produces a blocking finding in this review." : ", where it produces a warning in this review.");

            if(IsStagedReview)
                return line + (IsBlock ? ", where it blocks a push. Once committed, it would stop the push." : ", where it only warns. It would not stop the push.");

            if(IsFolderReview)
                return line + (IsBlock ? ", where it blocks a push." : ", where it only warns.") + " It was already in the code, so it stops no push today.";

            return line + (IsBlock ? ". It blocks this push." : ". It only warns, so it does not stop this push.");
        }
    }

    public IReadOnlyList<SentencePieceViewModel> Sentence
    {
        get
        {
            return _rule.Sentence;
        }
    }

    public bool HasSentence
    {
        get
        {
            return _rule.Sentence.Count > 0;
        }
    }

    public bool HasCode
    {
        get
        {
            return Lines.Count > 0 && !HasFix;
        }
    }

    /// <summary>
    /// Whether a button opens the finding's setting: it has one, and a file on disk holds it as the review read it.
    /// </summary>
    public bool HasSetting
    {
        get
        {
            return _place != null && _settingFile != null;
        }
    }

    public string OpenLineText
    {
        get
        {
            var line = _place == null ? (int?)null : _place.Line;

            return $"Open .editorconfig at line {line}";
        }
    }

    [RelayCommand(CanExecute = nameof(HasSetting))]
    private void OpenLine()
    {
        if(HasSetting)
            _origin.OpenSource(_settingFile, _place.Line);
    }

    public bool CanOpenRule
    {
        get
        {
            return _rule.CanOpen;
        }
    }

    public bool HasOpenActions
    {
        get { return HasSetting || CanOpenRule; }
    }

    public string SpokenName
    {
        get
        {
            var title = HasTitle ? " " + _rule.Title : string.Empty;

            return $"{EffectWord}, {Message}, {RuleId}{title}{(HasLine ? ", " + LineText : string.Empty)}, {(IsOpen ? "open" : "folded")}";
        }
    }

    /// <summary>The reviewed code and its copy on disk.</summary>
    public FindingSourceViewModel Source { get; }

    private void BuildLines()
    {
        var lines = Source.BuildLines(IsBlock);

        if(lines != null)
            Lines = lines;
    }

    partial void OnIsOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(SpokenName));
        if(value)
            Source.ReadCopy();

        if(value && Lines.Count == 0)
            BuildLines();

        if(value && _prepare != null && Preparation == null && !FileChanged && !IsFixed)
            Preparation = PrepareAsync(_prepare);
    }

    private async Task PrepareAsync(Func<Task<FixAnswer>> prepare)
    {
        IsPreparing = true;
        try
        {
            var answer = await prepare();

            if(FileChanged || IsFixed)
                return;

            if(answer.Fix == null)
            {
                if(answer.Reason != null)
                    PreparationProblem = answer.NoFixText;

                return;
            }

            // the places of the fix are lines of the copy it was made from; on another copy they name other code
            if(!FixInput.IsReviewedText(answer.Fix, _promptContent))
            {
                _copyNotReviewed = true;
                FileChanged = true;
                return;
            }

            var problem = answer.Fix.NoFixTextFor(_finding);

            if(problem != null)
            {
                PreparationProblem = problem;
                return;
            }

            Difference = FixDiff.Read(answer.Fix, _finding, _fileFindings, IsFolderReview);
            Preview = answer.Fix;
        }
        finally
        {
            IsPreparing = false;
        }
    }

    partial void OnIsPausedForRerunChanged(bool value)
    {
        Copy.IsAvailable = !value;
    }

    private bool CanApplyFix()
    {
        return OffersFix && !IsPausedForRerun;
    }

    [RelayCommand(CanExecute = nameof(CanApplyFix))]
    private async Task ApplyFixAsync()
    {
        var preview = Preview;

        if(preview == null || _fixes == null || !CanApplyFix())
            return;

        var applied = await _fixes.ApplyAsync(preview);

        if(applied.Succeeded)
        {
            var finished = FixFinished;

            if(finished != null)
                finished(this, preview);
        }
        else if(!IsFixed && !FileChanged)
        {
            ApplyFailure = applied;
        }
    }

    public void FileWasFixed(bool ruleFixed)
    {
        IsPreparing = false;
        ApplyFailure = null;
        if(!ruleFixed)
        {
            FileChanged = true;
            return;
        }

        IsOpen = false;
        IsFixed = true;
    }

    [RelayCommand]
    private void Toggle()
    {
        if(!IsFixed)
            IsOpen = !IsOpen;
    }

    [RelayCommand]
    private void OpenRule()
    {
        if(_rule.CanOpen)
            _openRule(_finding.RuleId);
    }
}