namespace CF.Analysis.Fixing;

/// <summary>
/// One step of a fix: a writer with the value it writes, or the plain form of a construct.
/// </summary>
internal sealed class FixStep
{
    private FixStep(IPropertyWriter writer, ReachableValue value, IPlainForm plainForm)
    {
        Writer = writer;
        Value = value;
        PlainForm = plainForm;
    }

    /// <summary>The writer of a property; nothing for a plain form.</summary>
    public IPropertyWriter Writer { get; }

    /// <summary>The value the writer writes, with whether it keeps the program; nothing for a plain form.</summary>
    public ReachableValue Value { get; }

    /// <summary>The plain form of a construct; nothing for a writer of a property.</summary>
    public IPlainForm PlainForm { get; }

    /// <summary>A step that writes a value with the writer of a property.</summary>
    public static FixStep Writing(IPropertyWriter writer, ReachableValue value)
    {
        return new FixStep(writer, value, null);
    }

    /// <summary>A step that writes a construct as its plain form.</summary>
    public static FixStep Removing(IPlainForm plainForm)
    {
        return new FixStep(null, null, plainForm);
    }
}