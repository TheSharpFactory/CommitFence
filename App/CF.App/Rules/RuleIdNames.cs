using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        if(!id.All(IsIdCharacter))
            return "An ID uses letters, digits, - and _ only.";

        var taken = Taken(id, definitions);

        return taken == null ? null : $"{taken.Id} is taken by “{taken.Title}”.";
    }

    /// <summary>The rule that already has this identifier; null when none has.</summary>
    public static RuleDefinition Taken(string id, IReadOnlyList<RuleDefinition> definitions)
    {
        return id.Length > 0 && id.All(IsIdCharacter) ? RuleId.FindTaken(id, definitions) : null;
    }

    /// <summary>An identifier to suggest in place of one that has a problem; null when it has none.</summary>
    public static string Suggested(string id, IReadOnlyList<RuleDefinition> definitions)
    {
        if(Problem(id, definitions) == null)
            return null;

        var cleaned = new string(id.Where(letter => IsIdCharacter(letter) || char.IsWhiteSpace(letter))
            .Select(letter => char.IsWhiteSpace(letter) ? '-' : letter).ToArray());

        if(cleaned.Length == 0)
            return Next(definitions);

        if(Taken(cleaned, definitions) == null)
            return cleaned;

        var numberStart = cleaned.Length;

        while(numberStart > 0 && char.IsAsciiDigit(cleaned[numberStart - 1]))
            numberStart--;

        var family = cleaned[..numberStart];
        var digits = cleaned[numberStart..];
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
        // a number with more digits than this is not one the next id could follow, so it is left out
        var numbers = definitions.Select(rule => TeamId().Match(rule.Id)).Where(match => match.Success && match.Groups["number"].Length <= LongestCountedNumber).ToList();
        var highest = numbers.Count == 0 ? 0 : numbers.Max(match => long.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture));
        var width = Math.Max(3, numbers.Count == 0 ? 3 : numbers.Max(match => match.Groups["number"].Value.Length));

        // an id that is left out of the count above, for its length, can still be the one that follows: no id is proposed twice
        var taken = new HashSet<string>(definitions.Select(rule => rule.Id), StringComparer.OrdinalIgnoreCase);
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
        return char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_';
    }

    [GeneratedRegex("^TEAM(?<number>[0-9]+)$")]
    private static partial Regex TeamId();
}