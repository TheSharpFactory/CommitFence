using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>The comparisons that a clause applies to one property.</summary>
internal sealed class PropertyComparisons
{
    public PropertyComparisons(string propertyName)
    {
        PropertyName = propertyName;
    }

    public string PropertyName { get; }

    public List<Comparison> Comparisons { get; } = new List<Comparison>();
}