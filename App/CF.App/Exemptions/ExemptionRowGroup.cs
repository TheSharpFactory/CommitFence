using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Exemptions;

/// <summary>
/// One row's worth of exemptions in a file, sharing a rule id and trimmed reason.
/// </summary>
internal sealed class ExemptionRowGroup
{
    public ExemptionRowGroup(string ruleId)
    {
        RuleId = ruleId;
        Entries = new List<ExemptionEntry>();
    }

    public string RuleId { get; }

    public List<ExemptionEntry> Entries { get; }
}