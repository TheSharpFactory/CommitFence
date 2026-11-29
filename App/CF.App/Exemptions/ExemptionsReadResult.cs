using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Exemptions;

internal sealed record ExemptionsReadResult(ExemptionScan Scan, string Failure, Dictionary<string, ExemptionRuleInfo> Rules);