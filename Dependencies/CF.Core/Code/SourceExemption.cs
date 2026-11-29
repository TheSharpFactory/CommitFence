namespace CF.Core.Code;

/// <summary>An exemption in a source file, with its one-based line and column.</summary>
public sealed class SourceExemption
{
    /// <summary>
    /// Creates the exemption that begins at one place of the file.
    /// </summary>
    /// <param name="line">The line of the comment, directive or attribute, from 1.</param>
    /// <param name="column">The column where it begins, from 1.</param>
    public SourceExemption(int line, int column)
    {
        Line = line;
        Column = column;
    }

    /// <summary>The line of the comment, directive or attribute, from 1.</summary>
    public int Line { get; init; }

    /// <summary>The column where it begins, from 1.</summary>
    public int Column { get; init; }

    /// <summary>The identifier it names, or null for a pragma that disables all warnings.</summary>
    public string RuleId { get; init; }

    /// <summary>The syntax the source uses.</summary>
    public ExemptionForm Form { get; init; }

    /// <summary>The reason as written, if any.</summary>
    public string Reason { get; init; }

    /// <summary>Whether an allow comment is the only text on its line.</summary>
    public bool CommentOnlyLine { get; init; }

    /// <summary>The rule or group of warnings the exemption names.</summary>
    public string Target
    {
        get
        {
            if(RuleId == null)
                return "all warnings";

            return RuleId;
        }
    }
}