using System;
using Avalonia.Data.Converters;

namespace CF.App.Parts;

/// <summary>
/// Adds zero-width break opportunities after path separators and joins text across hyphens and spaces. Selectable text
/// removes the layout markers before copying.
/// </summary>
internal static class PathBreaks
{
    private static string Break { get; } = "\u200B";
    private static string Join { get; } = "\u2060";

    public static readonly FuncValueConverter<string, string> Display = new FuncValueConverter<string, string>(FormatDisplay);

    /// <summary>
    /// Joins text across hyphens only, so a flag such as "skip-worktree" stays whole while the sentence around it still wraps at
    /// its spaces.
    /// </summary>
    public static readonly FuncValueConverter<string, string> Hyphens = new FuncValueConverter<string, string>(JoinHyphens);

    private static string FormatDisplay(string text)
    {
        return After(text != null ? text : string.Empty);
    }

    private static string JoinHyphens(string text)
    {
        var plain = text != null ? text : string.Empty;

        return plain.Replace("-", Join + "-" + Join, StringComparison.Ordinal);
    }

    public static string After(string text)
    {
        return text.Replace("-", Join + "-" + Join, StringComparison.Ordinal)
            .Replace(" ", Join + " " + Join, StringComparison.Ordinal)
            .Replace("\\", Join + "\\" + Break, StringComparison.Ordinal)
            .Replace("/", Join + "/" + Break, StringComparison.Ordinal);
    }

    public static string Without(string text)
    {
        return text.Replace(Break, string.Empty, StringComparison.Ordinal).Replace(Join, string.Empty, StringComparison.Ordinal);
    }
}