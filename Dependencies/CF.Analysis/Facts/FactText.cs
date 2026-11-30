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
    public static string Join(params string[] fields)
    {
        var escaped = new string[fields.Length];

        for(var i = 0; i < fields.Length; i++)
        {
            escaped[i] = Escape(fields[i]);
        }

        return string.Join("|", escaped);
    }

    private static string Escape(string field)
    {
        var builder = new StringBuilder();

        foreach(var letter in field)
        {
            AppendLetter(builder, letter);
        }

        return builder.ToString();
    }

    private static void AppendLetter(StringBuilder builder, char letter)
    {
        if(letter == '%' || letter == '|' || letter == '\n' || letter == '\r')
        {
            builder.Append('%').Append(((int)letter).ToString("X2"));
        }
        else
        {
            builder.Append(letter);
        }
    }
}