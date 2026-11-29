using System.Collections.Generic;
using System.Text;

namespace CF.Core.Setup;

/// <summary>A sentence with the runs a face can style individually.</summary>
public sealed record DoctorText
{
    /// <summary>
    /// Creates the sentence.
    /// </summary>
    /// <param name="parts">The runs in reading order.</param>
    public DoctorText(params IReadOnlyList<DoctorTextPart> parts)
    {
        Parts = parts;
    }

    /// <summary>The runs in reading order.</summary>
    public IReadOnlyList<DoctorTextPart> Parts { get; }

    /// <summary>The sentence as plain text.</summary>
    /// <returns>The text of every run, one after the other.</returns>
    public override string ToString()
    {
        var text = new StringBuilder();

        foreach(var part in Parts)
        {
            text.Append(part.Text);
        }

        return text.ToString();
    }
}