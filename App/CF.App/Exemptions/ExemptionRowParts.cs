using System;
using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Exemptions;

/// <summary>
/// What one row of the Exemptions screen is made of: its exemptions, their rule, whether it starts open, and how a line and a
/// rule are opened.
/// </summary>
internal sealed class ExemptionRowParts
{
    public IReadOnlyList<ExemptionEntry> Entries { get; init; }

    public ExemptionRuleInfo Rule { get; init; }

    public bool StartsOpen { get; init; }

    public Action<ExemptionEntry> OpenLine { get; init; }

    public Action<string> OpenRule { get; init; }
}