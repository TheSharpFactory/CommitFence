using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// Describes one property a rule may ask about: its name, where it comes from, what it holds.
/// </summary>
public sealed class PropertyDescriptor
{
    /// <summary>
    /// The name a rule uses.
    /// </summary>
    public string Name { get; init; }

    /// <summary>
    /// Whether the value comes from syntax or from meaning.
    /// </summary>
    public PropertyKind Kind { get; init; }

    /// <summary>
    /// The kind of value the property holds.
    /// </summary>
    public PropertyValueType ValueType { get; init; }

    /// <summary>
    /// What the property means, in a sentence.
    /// </summary>
    public string Description { get; init; }

    /// <summary>
    /// The texts a text property may hold; empty when any text will do.
    /// </summary>
    public IReadOnlyList<string> AllowedValues { get; init; }

    /// <summary>Whether the property reads the source file's name.</summary>
    public bool ReadsFileName { get; init; }

    /// <summary>The first CommitFence version that accepts this property in a rule, when a floor is needed.</summary>
    public string RuleVersion { get; init; }
}