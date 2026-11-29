using System;
using CF.Core.Services;

namespace CF.App.Exemptions;

/// <summary>
/// What the Exemptions screen is made of: the exemption and rule services, the folder that is open, and how it opens a rule and
/// narrows one.
/// </summary>
internal sealed class ExemptionsParts
{
    public IExemptionService Exemptions { get; init; }

    public IRuleService Rules { get; init; }

    public OpenedFolder Folder { get; init; }

    public Action<string> OpenRule { get; init; }

    public Action<string, string> Narrow { get; init; }
}