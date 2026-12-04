namespace CF.Analysis.Build;

/// <summary>
/// The comparisons a condition of a build file writes.
/// </summary>
internal enum ComparisonKind
{
    /// <summary>No comparison: the operand stands alone.</summary>
    None,

    /// <summary><c>==</c></summary>
    Equal,

    /// <summary><c>!=</c></summary>
    NotEqual,

    /// <summary><c>&lt;</c></summary>
    Less,

    /// <summary><c>&lt;=</c></summary>
    LessOrEqual,

    /// <summary><c>&gt;</c></summary>
    Greater,

    /// <summary><c>&gt;=</c></summary>
    GreaterOrEqual
}