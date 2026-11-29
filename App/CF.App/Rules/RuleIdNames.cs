using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CF.Core.Rules;

namespace CF.App.Rules;

/// <summary>
/// The identifiers of the team's rules: what is wrong with one a person types, the rule that already has it, one to suggest in
/// its place, and the next free one of the family "TEAM".
/// </summary>
internal static partial class RuleIdNames
{
    private static int LongestCountedNumber { get; } = 15;

    /// <summary>What is wrong with an identifier for a new rule; null when nothing is.</summary>
    public static string Problem(string id, IReadOnlyList<RuleDefinition> definitions)
    {
        if(id.Length == 0)
            return "A rule needs an ID.";

        if(!IsMadeOfIdCharacters(id))
            return "An ID uses letters, digits, - and _ only.";

        var taken = Taken(id, definitions);

        return taken == null ? null : $"{taken.Id} is taken by “{taken.Title}”.";
    }

    /// <summary>The rule that already has this identifier; null when none has.</summary>
    public static RuleDefinition Taken(string id, IReadOnlyList<RuleDefinition> definitions)
    {
        return id.Length > 0 && IsMadeOfIdCharacters(id) ? RuleId.FindTaken(id, definitions) : null;
    }

    /// <summary>An identifier to suggest in place of one that has a problem; null when it has none.</summary>
    public static string Suggested(string id, IReadOnlyList<RuleDefinition> definitions)
    {
        if(Problem(id, definitions) == null)
            return null;

        var cleaned = Cleaned(id);

        if(cleaned.Length == 0)
            return Next(definitions);

        if(Taken(cleaned, definitions) == null)
            return cleaned;

        var numberStart = cleaned.Length;

        while(numberStart > 0 && char.IsAsciiDigit(cleaned[numberStart - 1]))
            numberStart--;

        var family = cleaned.AsSpan(0, numberStart).ToString();
        var digits = cleaned.AsSpan(numberStart);
        var number = digits.Length == 0 ? System.Numerics.BigInteger.Zero : System.Numerics.BigInteger.Parse(digits, CultureInfo.InvariantCulture);
        var width = digits.Length == 0 ? 3 : digits.Length;
        string next;

        do
        {
            number++;
            next = family + number.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        }
        while(Taken(next, definitions) != null);

        return next;
    }

    /// <summary>
    /// An identifier for a new rule: the family of the team's own rules, "TEAM", and the number after the highest there is.
    /// The command line asks for it, so the page proposes one.
    /// </summary>
    public static string Next(IReadOnlyList<RuleDefinition> definitions)
    {
        var highest = HighestCountedNumber(definitions);
        var width = WidestCountedNumber(definitions);

        // an id that is left out of the count, for its length, can still be the one that follows: no id is proposed twice;
        // ids are compared without regard to case, as when a typed id is checked against the rules that exist
        var taken = IdsOf(definitions);
        string next;

        do
        {
            highest++;
            next = "TEAM" + highest.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        }
        while(taken.Contains(next));

        return next;
    }

    private static bool IsIdCharacter(char letter)
    {
        return char.IsAsciiLetterOrDigit(letter) || letter == '-' || letter == '_';
    }

    private static bool IsMadeOfIdCharacters(string id)
    {
        foreach(var letter in id)
        {
            if(!IsIdCharacter(letter))
                return false;
        }

        return true;
    }

    private static string Cleaned(string id)
    {
        var cleaned = new StringBuilder();

        foreach(var letter in id)
        {
            if(char.IsWhiteSpace(letter))
            {
                cleaned.Append('-');
                continue;
            }

            if(IsIdCharacter(letter))
                cleaned.Append(letter);
        }

        return cleaned.ToString();
    }

    // a number with more digits than this is not one the next id could follow, so it is left out
    private static string CountedNumberOf(string id)
    {
        var match = TeamId().Match(id);

        if(!match.Success)
            return null;

        var number = match.Groups["number"];

        if(number.Length > LongestCountedNumber)
            return null;

        return number.Value;
    }

    private static long HighestCountedNumber(IReadOnlyList<RuleDefinition> definitions)
    {
        var highest = 0L;

        foreach(var rule in definitions)
        {
            var number = CountedNumberOf(rule.Id);

            if(number != null)
                highest = Math.Max(highest, long.Parse(number, CultureInfo.InvariantCulture));
        }

        return highest;
    }

    private static int WidestCountedNumber(IReadOnlyList<RuleDefinition> definitions)
    {
        var width = 3;

        foreach(var rule in definitions)
        {
            var number = CountedNumberOf(rule.Id);

            if(number != null)
                width = Math.Max(width, number.Length);
        }

        return width;
    }

    private static HashSet<string> IdsOf(IReadOnlyList<RuleDefinition> definitions)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach(var rule in definitions)
        {
            ids.Add(rule.Id);
        }

        return ids;
    }

    [GeneratedRegex("^TEAM(?<number>[0-9]+)$")]
    private static partial Regex TeamId();
}