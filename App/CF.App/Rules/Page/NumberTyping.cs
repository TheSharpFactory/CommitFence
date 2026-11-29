using System.Globalization;
using System.Text;

namespace CF.App.Rules.Page;

/// <summary>
/// What a number may hold while it is typed in a picker, and what it is once it is kept.
/// </summary>
internal static class NumberTyping
{
    /// <summary>
    /// What a number may hold while it is typed: whole numbers, with a minus sign in front as the settings file allows.
    /// </summary>
    public static string Characters(string text)
    {
        var digits = new StringBuilder();

        foreach(var character in text)
        {
            if(char.IsAsciiDigit(character))
                digits.Append(character);
        }

        if(text.StartsWith('-'))
            return "-" + digits;

        return digits.ToString();
    }

    /// <summary>
    /// Whether every character of a text is a digit.
    /// </summary>
    public static bool AllDigits(string text)
    {
        foreach(var character in text)
        {
            if(!char.IsAsciiDigit(character))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a text is a whole number.
    /// </summary>
    public static bool IsNumber(string text)
    {
        return Characters(text) == text && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
    }

    /// <summary>
    /// The number a text holds, or 0 when it holds none.
    /// </summary>
    public static long ValueOf(string text)
    {
        if(long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var typed))
            return typed;

        return 0;
    }

    /// <summary>
    /// The text of a number after it was moved by a step; a count is never below 0.
    /// </summary>
    public static string Stepped(string text, int delta)
    {
        var number = ValueOf(text);

        if(number + delta < 0)
            return "0";

        return (number + delta).ToString(CultureInfo.InvariantCulture);
    }
}