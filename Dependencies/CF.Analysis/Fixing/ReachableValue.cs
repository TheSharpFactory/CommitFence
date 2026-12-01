using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// A value a writer can give a property at a place, and whether the program keeps doing what it did with it.
/// </summary>
internal sealed class ReachableValue
{
    public ReachableValue(PropertyValue value, bool keepsProgram)
    {
        Value = value;
        KeepsProgram = keepsProgram;
    }

    /// <summary>The value.</summary>
    public PropertyValue Value { get; }

    /// <summary>True when the program does the same with this value; false when the value changes what it does.</summary>
    public bool KeepsProgram { get; }
}