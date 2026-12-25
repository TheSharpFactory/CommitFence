using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace CF.Analysis.Style;

/// <summary>
/// What a review says for the checks of bodies: by the ID, which code is meant, and by the preference, which form it asks
/// for.
/// </summary>
internal static class BodyMessages
{
    private static readonly FrozenDictionary<string, string> _namesById = CreateNamesById();

    /// <summary>
    /// The title of a check, as the rule of the file it is on for.
    /// </summary>
    /// <param name="option">One of the checks of <see cref="BodyOptions" />.</param>
    /// <returns>The title, without a full stop.</returns>
    public static string TitleOf(StyleOption option)
    {
        var name = NameOf(option);

        switch(option.Choice)
        {
            case StylePreference.BlockBody:
                return "Use block body for " + name;
            case StylePreference.ExpressionBody:
                return "Use expression body for " + name;
            case StylePreference.SingleLineExpressionBody:
                return "Use expression body for " + name + " when it fits on one line";
            default:
                throw new ArgumentOutOfRangeException(nameof(option), option.Choice, null);
        }
    }

    /// <summary>
    /// What to do at a place a check found.
    /// </summary>
    /// <param name="option">One of the checks of <see cref="BodyOptions" />.</param>
    /// <returns>One sentence.</returns>
    public static string MessageOf(StyleOption option)
    {
        var name = NameOf(option);

        switch(option.Choice)
        {
            case StylePreference.BlockBody:
                return "Write the body of this " + name + " with braces.";
            case StylePreference.ExpressionBody:
            case StylePreference.SingleLineExpressionBody:
                return "Write the body of this " + name + " as an expression after an arrow, without braces.";
            default:
                throw new ArgumentOutOfRangeException(nameof(option), option.Choice, null);
        }
    }

    private static string NameOf(StyleOption option)
    {
        if(_namesById.TryGetValue(option.Id, out var name))
            return name;

        throw new ArgumentOutOfRangeException(nameof(option), option.Id, null);
    }

    private static FrozenDictionary<string, string> CreateNamesById()
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "IDE0021", "constructor" },
            { "IDE0022", "method" },
            { "IDE0023", "conversion operator" },
            { "IDE0024", "operator" },
            { "IDE0025", "property" },
            { "IDE0026", "indexer" },
            { "IDE0027", "accessor" },
            { "IDE0053", "lambda" },
            { "IDE0061", "local function" }
        };

        return names.ToFrozenDictionary(StringComparer.Ordinal);
    }
}