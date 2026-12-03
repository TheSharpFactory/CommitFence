using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// A value a writer was asked to give a property.
/// </summary>
internal sealed class WrittenValue
{
    public WrittenValue(string property, PropertyValue value)
    {
        Property = property;
        Value = value;
    }

    /// <summary>The property.</summary>
    public string Property { get; }

    /// <summary>The value asked.</summary>
    public PropertyValue Value { get; }
}