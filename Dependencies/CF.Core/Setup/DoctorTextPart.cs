namespace CF.Core.Setup;

/// <summary>A run of prose or code in a Doctor sentence.</summary>
public sealed record DoctorTextPart
{
    /// <summary>
    /// Creates the run.
    /// </summary>
    /// <param name="text">The text to display.</param>
    /// <param name="isCode">Whether this is a path, command or name to show in code type.</param>
    public DoctorTextPart(string text, bool isCode)
    {
        Text = text;
        IsCode = isCode;
    }

    /// <summary>The text to display.</summary>
    public string Text { get; }

    /// <summary>Whether this is a path, command or name to show in code type.</summary>
    public bool IsCode { get; }

    /// <summary>Creates a run of prose.</summary>
    /// <param name="text">The text to display.</param>
    /// <returns>A run of prose.</returns>
    public static implicit operator DoctorTextPart(string text)
    {
        return new DoctorTextPart(text, false);
    }

    /// <summary>Creates a run of prose.</summary>
    /// <param name="text">The text to display.</param>
    /// <returns>A run of prose.</returns>
    public static DoctorTextPart FromString(string text)
    {
        return text;
    }

    /// <summary>Creates a run of code.</summary>
    /// <param name="text">The path, command or name to display.</param>
    /// <returns>A run of code.</returns>
    public static DoctorTextPart CodeText(string text)
    {
        return new DoctorTextPart(text, true);
    }
}