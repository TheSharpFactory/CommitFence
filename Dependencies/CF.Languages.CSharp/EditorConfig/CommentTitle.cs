using System;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// Turns the words of a comment into a rule's title: without a leading rule id and without a closing full stop.
/// </summary>
internal static class CommentTitle
{
    /// <summary>
    /// The title in the comment, or nothing when the comment is missing or says nothing.
    /// </summary>
    public static string From(ReadOnlySpan<char> comment)
    {
        var title = comment.TrimStart();
        var idLength = ReadIdLength(title);

        if(idLength > 0)
            title = title.Slice(idLength + 1);

        return Clean(title);
    }

    /// <summary>
    /// The length of the rule id immediately before its colon, or zero when the text starts with something else.
    /// </summary>
    public static int ReadIdLength(ReadOnlySpan<char> text)
    {
        var length = 0;

        while(length < text.Length && char.IsAsciiLetter(text[length]))
        {
            length++;
        }

        var letters = length;

        if(letters == 0)
            return 0;

        while(length < text.Length && char.IsDigit(text[length]))
        {
            length++;
        }

        return length > letters && length < text.Length && text[length] == ':' ? length : 0;
    }

    /// <summary>
    /// Trims a title's surrounding whitespace and closing full stops.
    /// </summary>
    public static string Clean(ReadOnlySpan<char> title)
    {
        var cleaned = title.Trim().TrimEnd(". ".AsSpan());

        return cleaned.IsEmpty ? null : cleaned.ToString();
    }
}