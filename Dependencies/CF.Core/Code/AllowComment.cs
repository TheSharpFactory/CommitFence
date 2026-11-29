using System;
using System.Buffers;

namespace CF.Core.Code;

/// <summary>Reads the shared allow syntax after the language has identified a comment.</summary>
public static class AllowComment
{
    private static readonly SearchValues<char> _spaces = SearchValues.Create(" \t\r\n");
    private static readonly SearchValues<char> _idSeparators = SearchValues.Create(" \t\r\n,;");

    /// <summary>The marker that begins an allow comment.</summary>
    public static string Marker { get; } = "commitfence:allow";

    /// <summary>Reads the rule and reason from comment text without its language delimiters.</summary>
    /// <param name="text">The comment body without leading or trailing comment delimiters.</param>
    /// <param name="line">The 1-based line number of the comment.</param>
    /// <param name="column">The 1-based column number where the comment starts.</param>
    /// <param name="commentOnlyLine">Whether the comment appears on a line with no code before it.</param>
    /// <returns>The parsed exemption, or <c>null</c> if the comment is not a valid allow directive.</returns>
    public static SourceExemption Read(string text, int line, int column, bool commentOnlyLine)
    {
        var content = text.AsSpan().Trim();

        if(!content.StartsWith(Marker, StringComparison.Ordinal) || content.Length <= Marker.Length || !char.IsWhiteSpace(content[Marker.Length]))
            return null;

        var ruleAndReason = content.Slice(Marker.Length).Trim();
        var colon = ruleAndReason.IndexOf(':');
        var space = ruleAndReason.IndexOfAny(_spaces);
        var id = ReadRuleId(ruleAndReason, colon, space);

        if(id.IsEmpty || id.ContainsAny(_idSeparators))
            return null;

        var reason = colon < 0 ? ReadOnlySpan<char>.Empty : ruleAndReason.Slice(colon + 1).Trim();

        return new SourceExemption(line, column)
        {
            RuleId = id.ToString(),
            Form = ExemptionForm.AllowComment,
            Reason = reason.IsEmpty ? null : reason.ToString(),
            CommentOnlyLine = commentOnlyLine
        };
    }

    private static ReadOnlySpan<char> ReadRuleId(ReadOnlySpan<char> ruleAndReason, int colon, int space)
    {
        if(colon < 0 && space >= 0)
            return ruleAndReason.Slice(0, space);

        if(colon < 0)
            return ruleAndReason.Trim();

        return ruleAndReason.Slice(0, colon).Trim();
    }
}