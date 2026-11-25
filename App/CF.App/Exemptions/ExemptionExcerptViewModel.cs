using System.Globalization;
using CF.App.Parts;
using CF.Core.Code;
using CF.Core.Services;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Exemptions;

/// <summary>The code around one exemption and the actions after it.</summary>
internal sealed class ExemptionExcerptViewModel
{
    private readonly ExemptionEntry _entry;

    public ExemptionExcerptViewModel(ExemptionEntry entry, Action<ExemptionEntry> openLine, IRelayCommand? openRule)
    {
        _entry = entry;
        OpenLineCommand = new RelayCommand(() => openLine(entry));
        OpenRuleCommand = openRule;
    }

    public IReadOnlyList<FileLineViewModel> Lines
    {
        get { return field ??= ExemptionCode.Lines(_entry); }
    }

    public bool IsFinding
    {
        get { return _entry.IsFinding; }
    }

    public string HintMarked
    {
        get { return $"**This line is a finding:** an exemption needs a reason. Write why after the rule: `// {AllowComment.Marker} {_entry.RuleId}: ` and the reason."; }
    }

    public string OpenLineText
    {
        get { return "Open at line " + _entry.Line.ToString(CultureInfo.InvariantCulture); }
    }

    public IRelayCommand OpenLineCommand { get; }

    public IRelayCommand? OpenRuleCommand { get; }

    public bool CanOpenRule
    {
        get { return OpenRuleCommand != null; }
    }
}
