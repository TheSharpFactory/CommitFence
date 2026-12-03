using System.Globalization;

namespace CF.Core.Fixes;

/// <summary>The sentences a person reads when a fix cannot be made, and the notes that go with a fix.</summary>
internal static class FixSentences
{
    private static string Prefix { get; } = "No automatic fix: ";

    public static string NotCovered { get; } = "This rule does not cover this file.";

    public static string NoWriter { get; } = "No automatic fix for this rule.";

    public static string NothingToFix { get; } = "Nothing to fix: this file does not break the rule.";

    public static string LineEndingsOnly { get; } = "The fix changes only the line endings of this file: the text of its lines stays the same.";

    public static string UnknownEncoding { get; } = Prefix + "the file is not UTF-8 or UTF-16.";

    public static string OutsideFolder { get; } = Prefix + "the file is not in the working folder of the repository.";

    public static string NoSuchRule(string ruleId)
    {
        return Prefix + "no active rule has the id \"" + ruleId + "\".";
    }

    public static string BehindLinkOutside(string link)
    {
        return Prefix + "the file lies behind the link " + link + ", which leads outside the working folder of the repository.";
    }

    public static string BehindUnreadableLink(string link)
    {
        return Prefix + "the file lies behind the link " + link + ", and where that link leads cannot be read.";
    }

    public static string Because(string reason)
    {
        return Prefix + reason;
    }

    public static string NotFixedPlaces(string firstReason, int more)
    {
        if(more == 0)
            return Prefix + firstReason;

        return string.Create(CultureInfo.InvariantCulture, $"{Prefix}{firstReason} (and {more} more {(more == 1 ? "place" : "places")})");
    }
}