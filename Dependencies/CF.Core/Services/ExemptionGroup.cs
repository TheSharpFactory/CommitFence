using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>Exemptions with the same path or rule identifier, in scan order.</summary>
internal sealed class ExemptionGroup
{
    public ExemptionGroup(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public List<ExemptionEntry> Entries { get; } = new List<ExemptionEntry>();
}