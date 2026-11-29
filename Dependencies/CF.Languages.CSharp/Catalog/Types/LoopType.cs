using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The loop artifact type: a for, foreach, while or do statement.
/// </summary>
internal static class LoopType
{
    public static string Loop { get; } = "loop";
    public static string Kind { get; } = "kind";
    public static string Counter { get; } = "counter";
    public static string StartsAtZero { get; } = "startsAtZero";
    public static string ForDepth { get; } = "forDepth";

    private static readonly string[] _kinds = { "for", "foreach", "while", "do" };

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            CoverageSyntax(Kind, PropertyValueType.Text, "The loop keyword: for, foreach, while or do.", _kinds),
            CoverageSyntax(CSharpNames.Braces, PropertyValueType.Boolean, "Whether the body is written inside braces.", NoValues),
            CoverageSyntax(Counter, PropertyValueType.Text, "For a for loop, the name of its first declared variable; empty otherwise or when it declares none.", NoValues),
            CoverageSyntax(StartsAtZero, PropertyValueType.Boolean, "For a for loop, whether its first declared variable starts at the integer literal 0 or 0L.", NoValues),
            CoverageSyntax(ForDepth, PropertyValueType.Number, "How many for loops that declare a variable surround this loop in the same method, starting again inside a lambda or local function.", NoValues),
            CoverageSyntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the loop takes, from its first keyword (await included) to its end.", NoValues)
        };

        return new ArtifactType(Loop, "A for, foreach, while or do loop.", properties) { RuleVersion = CoverageRuleVersion };
    }
}