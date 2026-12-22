using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CF.App.Rules.Page;

namespace CF.App.Rules;

/// <summary>
/// The words of a text about rules, a word being as long a run of letters, digits and underscores as there is: a number or the
/// name of a property is changed only when it is a whole word, never when it is a part of a longer one such as "TEAM010".
/// </summary>
internal static class RuleTextWords
{
    /// <summary>The sentence with each word that is a number between "**", which shows it bold.</summary>
    public static string BoldNumbers(string sentence)
    {
        var said = new StringBuilder();
        var start = 0;

        while(start < sentence.Length)
        {
            var end = EndOfPiece(sentence, start);
            var piece = sentence.AsSpan(start, end - start);

            if(IsNumber(piece))
            {
                said.Append("**").Append(piece).Append("**");
            }
            else
            {
                said.Append(piece);
            }

            start = end;
        }

        return said.ToString();
    }

    /// <summary>The text with each word that is exactly one of these property names said as the page's pickers say it.</summary>
    public static string SayPropertyNames(string text, IReadOnlyList<string> propertyNames)
    {
        var names = new HashSet<string>(propertyNames, StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();
        var said = new StringBuilder();
        var start = 0;

        while(start < text.Length)
        {
            var end = EndOfPiece(text, start);
            var piece = text.AsSpan(start, end - start);

            if(names.TryGetValue(piece, out var name))
            {
                said.Append(RuleCatalog.Words(name));
            }
            else
            {
                said.Append(piece);
            }

            start = end;
        }

        return said.ToString();
    }

    // a piece is a whole word, or one character that is part of no word
    private static int EndOfPiece(string text, int start)
    {
        var end = start;

        while(end < text.Length && IsWordCharacter(text[end]))
            end++;

        return end == start ? start + 1 : end;
    }

    // letters and decimal digits of any alphabet, the marks written on them, the underscore and its like, and the two joiners
    private static bool IsWordCharacter(char letter)
    {
        if(char.IsLetterOrDigit(letter) || letter == '\u200C' || letter == '\u200D')
            return true;

        var category = char.GetUnicodeCategory(letter);

        return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.ConnectorPunctuation;
    }

    private static bool IsNumber(ReadOnlySpan<char> piece)
    {
        foreach(var letter in piece)
        {
            if(!char.IsDigit(letter))
                return false;
        }

        return true;
    }
}