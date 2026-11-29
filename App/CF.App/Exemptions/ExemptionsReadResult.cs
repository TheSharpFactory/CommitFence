using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Exemptions;

internal sealed record ExemptionsReadResult
{
    public ExemptionsReadResult(ExemptionScan scan, string failure, Dictionary<string, ExemptionRuleInfo> rules)
    {
        Scan = scan;
        Failure = failure;
        Rules = rules;
    }

    public ExemptionScan Scan { get; }

    public string Failure { get; }

    public Dictionary<string, ExemptionRuleInfo> Rules { get; }
}