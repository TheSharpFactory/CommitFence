using System;
using System.Collections.Generic;

namespace CF.Analysis.Build;

/// <summary>
/// The small pieces of the text of a build file: a name, a group in parentheses, the arguments of a function.
/// </summary>
internal static class BuildText
{
    /// <summary>
    /// Whether the text is a plain name of a property: letters, digits, underscores and hyphens, starting with a letter or an
    /// underscore.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True for a plain name.</returns>
    public static bool IsName(ReadOnlySpan<char> text)
    {
        if(text.Length == 0 || !(char.IsAsciiLetter(text[0]) || text[0] == '_'))
            return false;

        foreach(var character in text)
        {
            if(!IsNameCharacter(character))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a character can be part of a name or a bare word of a condition.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a letter, a digit, an underscore, a hyphen or a dot.</returns>
    public static bool IsWordCharacter(char character)
    {
        return IsNameCharacter(character) || character == '.';
    }

    /// <summary>
    /// The place of the parenthesis that closes the one at a place, passing over nested groups and quoted texts.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="open">The place of the opening parenthesis.</param>
    /// <returns>The place of the closing parenthesis; -1 when there is none.</returns>
    public static int CloseOf(ReadOnlySpan<char> text, int open)
    {
        var depth = 0;
        var quoted = false;

        for(var i = open; i < text.Length; i++)
        {
            var character = text[i];

            if(character == '\'')
            {
                quoted = !quoted;
                continue;
            }

            if(quoted)
                continue;

            if(character == '(')
            {
                depth++;
            }
            else if(character == ')')
            {
                depth--;

                if(depth == 0)
                    return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The arguments of a function, split at the commas that are not inside a quoted text or a group.
    /// </summary>
    /// <param name="text">The text between the parentheses of the call.</param>
    /// <returns>Each argument as it is written.</returns>
    public static List<string> Arguments(ReadOnlySpan<char> text)
    {
        var arguments = new List<string>();
        var depth = 0;
        var quoted = false;
        var start = 0;

        for(var i = 0; i < text.Length; i++)
        {
            var character = text[i];

            if(character == '\'')
            {
                quoted = !quoted;
            }
            else if(!quoted && character == '(')
            {
                depth++;
            }
            else if(!quoted && character == ')')
            {
                depth--;
            }
            else if(!quoted && depth == 0 && character == ',')
            {
                arguments.Add(text.Slice(start, i - start).ToString());
                start = i + 1;
            }
        }

        if(text.Length > 0)
            arguments.Add(text.Slice(start).ToString());

        return arguments;
    }

    /// <summary>
    /// The parts of a list written with semicolons, each trimmed; an empty part is left out.
    /// </summary>
    /// <param name="text">The list, such as A;B;C.</param>
    /// <returns>Each part, in order.</returns>
    public static List<string> Parts(ReadOnlySpan<char> text)
    {
        var parts = new List<string>();
        var rest = text;

        while(rest.Length > 0)
        {
            var end = rest.IndexOf(';');
            var part = (end >= 0 ? rest.Slice(0, end) : rest).Trim();

            rest = end >= 0 ? rest.Slice(end + 1) : ReadOnlySpan<char>.Empty;

            if(part.Length > 0)
                parts.Add(part.ToString());
        }

        return parts;
    }

    private static bool IsNameCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character == '_' || character == '-';
    }
}