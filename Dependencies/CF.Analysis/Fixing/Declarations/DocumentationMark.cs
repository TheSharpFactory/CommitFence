namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The marks of a documentation comment, written once and shared by whoever reads or writes one.
/// </summary>
internal static class DocumentationMark
{
    /// <summary>What a line of a documentation comment starts with.</summary>
    public static string Line { get; } = "///";
}