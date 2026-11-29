using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>A statement directly inside a block or a switch section.</summary>
internal static class StatementType
{
    /// <summary>The artifact type name used in rules.</summary>
    public static string Name { get; } = "statement";
    /// <summary>The property name used in rules.</summary>
    public static string Kind { get; } = "kind";
    /// <summary>The property name used in rules.</summary>
    public static string BlankLineBefore { get; } = "blankLineBefore";
    /// <summary>The property name used in rules.</summary>
    public static string Follows { get; } = "follows";
    /// <summary>The property name used in rules.</summary>
    public static string GuardsPrevious { get; } = "guardsPrevious";
    /// <summary>The property name used in rules.</summary>
    public static string FirstAssert { get; } = "firstAssert";

    private static readonly string[] _kinds =
    {
        "declaration", "expression", "if", "return", "throw", "break", "continue", "for", "foreach", "while",
        "do", "switch", "try", "using", "lock", "block", "yield", "goto", "local-function", "empty", "checked",
        "fixed", "unsafe", "labeled", "other"
    };

    private static readonly string[] _predecessors = { "none", "early-exit", "opening-declaration", "declaration", "other" };

    /// <summary>Makes the statement artifact type with its syntax properties.</summary>
    /// <returns>The descriptor used by the catalog.</returns>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            CoverageSyntax(Kind, PropertyValueType.Text, "The statement's syntax kind.", _kinds),
            CoverageSyntax(BlankLineBefore, PropertyValueType.Boolean, "Whether a whitespace-only line separates the statement from its predecessor, the opening brace, or the last switch label.", NoValues),
            CoverageSyntax(Follows, PropertyValueType.Text, "What precedes the statement in its block or switch section: none when it is the first, early-exit after an if without else whose body is only a return, continue, break or throw, opening-declaration after a local declaration with only local declarations before it, declaration after any other local declaration, or other.", _predecessors),
            CoverageSyntax(GuardsPrevious, PropertyValueType.Boolean, "Whether this is an if whose condition reads a local declared by the preceding statement.", NoValues),
            CoverageSyntax(FirstAssert, PropertyValueType.Boolean, "Whether this is the first statement of an xUnit test method to contain an Assert call, after an earlier statement.", NoValues),
            CoverageSyntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the statement occupies, including its first and last lines.", NoValues)
        };

        return new ArtifactType(Name, "A C# statement directly inside a block or switch section.", properties) { RuleVersion = CoverageRuleVersion };
    }
}