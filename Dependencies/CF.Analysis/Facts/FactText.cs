using System;
using System.Buffers;
using System.Text;

namespace CF.Analysis.Facts;

/// <summary>
/// Writes the fields of a key into one line.
/// </summary>
/// <remarks>
/// A key is fields separated by a vertical bar; the characters that would break the line or the fields are written as
/// a percent sign and two hexadecimal digits. The keys are ordered as text, so the order of the fields and the bar fix
/// the order of what they name.
/// </remarks>
internal static class FactText
{
    private static readonly SearchValues<char> _escapedLetters = SearchValues.Create("%|\n\r");

    public static string Join(params string[] fields)
    {
        foreach(var field in fields)
        {
            if(field.AsSpan().ContainsAny(_escapedLetters))
                return JoinEscaped(fields);
        }

        // almost every key: nothing to escape, so the key is the only string made
        return string.Join('|', fields);
    }

    private static string JoinEscaped(string[] fields)
    {
        var builder = new StringBuilder();

        for(var i = 0; i < fields.Length; i++)
        {
            if(i > 0)
                builder.Append('|');

            AppendEscaped(builder, fields[i]);
        }

        return builder.ToString();
    }

    private static void AppendEscaped(StringBuilder builder, string field)
    {
        foreach(var letter in field)
        {
            if(_escapedLetters.Contains(letter))
            {
                builder.Append('%').Append(((int)letter).ToString("X2"));
            }
            else
            {
                builder.Append(letter);
            }
        }
    }
}