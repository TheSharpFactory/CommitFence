using System.Globalization;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Exemptions;

/// <summary>
/// The exemptions of one rule with the same reason in a file, with an excerpt for each line.
/// </summary>
internal sealed partial class ExemptionRowViewModel : ExemptionListItem
{
    private readonly IReadOnlyList<ExemptionEntry> _entries;
    private readonly Action<ExemptionEntry> _openLine;
    private readonly Action<string> _openRule;

    public ExemptionRowViewModel(IReadOnlyList<ExemptionEntry> entries, ExemptionRuleInfo rule, bool startsOpen, Action<ExemptionEntry> openLine, Action<string> openRule)
    {
        _entries = entries;
        Rule = rule;
        IsFinding = entries.Any(entry => entry.IsFinding);
        _openLine = openLine;
        _openRule = openRule;
        IsOpen = startsOpen;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsOpen { get; set; }

    public ExemptionRuleInfo Rule { get; }

    public string RuleId
    {
        get { return Rule.Id; }
    }

    public IReadOnlyList<ExemptionExcerptViewModel> Excerpts
    {
        get
        {
            return field ??= _entries.Select((entry, index) => new ExemptionExcerptViewModel(
                entry, _openLine, Rule.IsKnown && index == _entries.Count - 1 ? OpenRuleCommand : null)).ToList();
        }
    }

    /// <summary>
    /// A finding: an allow comment with no reason. Its title is the stop sign and "No reason given".
    /// </summary>
    public bool IsFinding { get; }

    /// <summary>
    /// A pragma or an attribute with no reason: "No reason given" in the quiet type, with no mark (it is not a finding).
    /// </summary>
    public bool HasQuietNoReason
    {
        get { return !IsFinding && !HasReason; }
    }

    public bool HasReason
    {
        get { return !string.IsNullOrWhiteSpace(Reason); }
    }

    public string Reason
    {
        get { return _entries[0].Reason ?? string.Empty; }
    }

    public string NoReason
    {
        get { return HasReason ? string.Empty : ExemptionWords.NoReason; }
    }

    public bool HasRuleTitle
    {
        get { return Rule.HasTitle; }
    }

    public string RuleTitle
    {
        get { return Rule.Title; }
    }

    /// <summary>
    /// The forms used by directives or attributes. Allow comments stand in the code when the row opens.
    /// </summary>
    public string? FormText
    {
        get
        {
            if(!HasMultipleLines)
                return ExemptionWords.FormOf(_entries[0].Form);

            var forms = string.Join(", ", _entries.Select(entry => ExemptionWords.FormOf(entry.Form)).OfType<string>().Distinct(StringComparer.Ordinal));
            return forms.Length == 0 ? null : forms;
        }
    }

    public bool HasForm
    {
        get { return FormText != null; }
    }

    public string LineText
    {
        get { return HasMultipleLines ? CountText + " lines" : "line " + LineNumber(_entries[0]); }
    }

    public bool HasMultipleLines
    {
        get { return _entries.Count > 1; }
    }

    public string LinesMeta
    {
        get { return HasMultipleLines ? "lines " + LineNumbers : string.Empty; }
    }

    private string CountText
    {
        get { return _entries.Count.ToString(CultureInfo.InvariantCulture); }
    }

    private string LineNumbers
    {
        get
        {
            if(_entries.Count > 6)
                return $"{string.Join(", ", _entries.Take(3).Select(LineNumber))} and {(_entries.Count - 3).ToString(CultureInfo.InvariantCulture)} more";

            return $"{string.Join(", ", _entries.Take(_entries.Count - 1).Select(LineNumber))} and {LineNumber(_entries[^1])}";
        }
    }

    public string SpokenName
    {
        get
        {
            var reason = IsFinding ? $"{ExemptionWords.NoReason}, a finding" : ExemptionWords.ReasonOf(_entries[0]);
            var lines = HasMultipleLines ? $"{LineText}: {LineNumbers}" : LineText;
            return $"{RuleId}, {reason}, {lines}, {(IsOpen ? "expanded" : "folded")}";
        }
    }

    private static string LineNumber(ExemptionEntry entry)
    {
        return entry.Line.ToString(CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
    }

    [RelayCommand]
    private void OpenRule()
    {
        _openRule(RuleId);
    }
}
