using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The modifier keywords the model has a member for, and which member each one belongs to.
/// </summary>
internal static class ModifierKeywords
{
    /// <summary>The keyword of public.</summary>
    public static string Public { get; } = "public";

    /// <summary>The keyword of private.</summary>
    public static string Private { get; } = "private";

    /// <summary>The keyword of protected.</summary>
    public static string Protected { get; } = "protected";

    /// <summary>The keyword of internal.</summary>
    public static string Internal { get; } = "internal";

    /// <summary>The keyword of static.</summary>
    public static string Static { get; } = "static";

    /// <summary>The keyword of readonly.</summary>
    public static string Readonly { get; } = "readonly";

    /// <summary>The keyword of abstract.</summary>
    public static string Abstract { get; } = "abstract";

    /// <summary>The keyword of sealed.</summary>
    public static string Sealed { get; } = "sealed";

    /// <summary>The keyword of override.</summary>
    public static string Override { get; } = "override";

    /// <summary>The keyword of virtual.</summary>
    public static string Virtual { get; } = "virtual";

    /// <summary>The keyword of new.</summary>
    public static string New { get; } = "new";

    /// <summary>The keyword of partial.</summary>
    public static string Partial { get; } = "partial";

    /// <summary>The keyword of async, which no word of the modifiers ever changes.</summary>
    public static string Async { get; } = "async";

    /// <summary>The four access keywords.</summary>
    public static IReadOnlyList<string> Access { get; } = new List<string> { Public, Private, Protected, Internal };

    /// <summary>The keywords of the inheritance modifier.</summary>
    public static IReadOnlyList<string> Inheritance { get; } = new List<string> { Abstract, Sealed, Override, Virtual, New };

    private static readonly FrozenSet<string> _all = CreateAll();

    /// <summary>Whether the text is a modifier keyword the reader of the code reads as a modifier.</summary>
    /// <param name="text">The text of a token.</param>
    public static bool IsModifier(string text)
    {
        return _all.Contains(text);
    }

    /// <summary>Whether the text is one of the access keywords.</summary>
    /// <param name="text">The text of a token.</param>
    public static bool IsAccess(string text)
    {
        return Contains(Access, text);
    }

    /// <summary>Whether the text is one of the keywords of the inheritance modifier.</summary>
    /// <param name="text">The text of a token.</param>
    public static bool IsInheritance(string text)
    {
        return Contains(Inheritance, text);
    }

    /// <summary>Whether the keyword is among the words.</summary>
    /// <param name="words">The modifier keywords of a declaration.</param>
    /// <param name="keyword">The keyword.</param>
    public static bool Has(IReadOnlyList<string> words, string keyword)
    {
        return Contains(words, keyword);
    }

    private static bool Contains(IReadOnlyList<string> keywords, string text)
    {
        foreach(var keyword in keywords)
        {
            if(string.CompareOrdinal(keyword, text) == 0)
                return true;
        }

        return false;
    }

    private static FrozenSet<string> CreateAll()
    {
        var all = new HashSet<string>(StringComparer.Ordinal);

        all.UnionWith(Access);
        all.UnionWith(Inheritance);
        all.Add(Static);
        all.Add(Readonly);
        all.Add(Partial);
        all.Add(Async);

        return all.ToFrozenSet(StringComparer.Ordinal);
    }
}