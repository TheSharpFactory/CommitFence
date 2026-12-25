using CF.Analysis.Style;
using CF.Core.Rules;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The answers are the ones the SDK's analyzers give for the same settings, except where a preference is absent or
/// cannot be read: the SDK then falls back to a default of its own.
/// </summary>
public sealed class StyleOptionsTests
{
    private static string Blanks { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string Namespaces { get; } = "csharp_style_namespace_declarations";
    private static string Usings { get; } = "csharp_using_directive_placement";
    private static string Modifiers { get; } = "csharp_preferred_modifier_order";
    private static string Category { get; } = "dotnet_analyzer_diagnostic.category-Style.severity";
    private static string RootPath { get; } = "/repo/.editorconfig";
    private static string ChildPath { get; } = "/repo/child/.editorconfig";

    private EditorConfigStyle _refused;

    private static EditorConfigStyle Style(params string[] texts)
    {
        var configs = new ProjectFileText[texts.Length];
        var paths = new string[] { RootPath, ChildPath };

        for(var i = 0; i < texts.Length; i++)
        {
            configs[i] = new ProjectFileText(paths[i], texts[i]);
        }

        return new EditorConfigStyle(configs);
    }

    private static string Origin(StyleSetting setting)
    {
        return setting.File + ":" + setting.Line + " [" + setting.Section + "] " + setting.Key + "=" + setting.Value;
    }

    /// <summary>
    /// The one check of a file that has a single preference, or "off".
    /// </summary>
    private static string Told(StyleOptions options)
    {
        if(options.AreAllOff)
            return "off";

        foreach(var option in new StyleOption[] { options.NamespaceDeclaration, options.UsingPlacement, options.ModifierOrder })
        {
            if(option != null)
                return option.Id + " " + option.Choice + " " + option.Severity + (option.HasVisibleSuffix ? " suffix" : "");
        }

        return "another check";
    }

    /// <summary>
    /// A nearer file and a narrower section each change one check and leave the others as they were.
    /// </summary>
    [Fact]
    public void EachCheckNamesTheLinesThatDecideIt()
    {
        var order = "public,private,protected,internal,static,extern,new,virtual,abstract,sealed,override,readonly,unsafe,volatile,async";
        var root = "root = true\n[*.cs]\n" + Category + " = error\n" + Blanks + " = false:error\n" + Modifiers + " = " + order + "\n"
            + Usings + " = outside_namespace:error\n" + Namespaces + " = file_scoped:error\n[Old.cs]\n" + Namespaces + " = block_scoped:warning\n";
        var style = Style(root, "[*.cs]\ndotnet_diagnostic.IDE0065.severity = suggestion\n" + Blanks + " = unset\n");

        var plain = style.ForFile("/repo/A.cs");
        var old = style.ForFile("/repo/child/Old.cs");

        var category = RootPath + ":3 [*.cs] " + Category + "=error";

        Assert.Equal("IDE2000", plain.MultipleBlankLines.Id);
        Assert.Equal("IDE0161", plain.NamespaceDeclaration.Id);
        Assert.Equal(RootPath + ":7 [*.cs] " + Namespaces + "=file_scoped:error", Origin(plain.NamespaceDeclaration.Preference));

        Assert.Equal("IDE0036", plain.ModifierOrder.Id);
        Assert.Equal("error", plain.ModifierOrder.Severity);
        Assert.False(plain.ModifierOrder.HasVisibleSuffix);
        Assert.Equal(RootPath + ":5 [*.cs] " + Modifiers + "=" + order, Origin(plain.ModifierOrder.Preference));
        Assert.Equal(category, Origin(plain.ModifierOrder.SeveritySource));

        Assert.Null(old.MultipleBlankLines);
        Assert.Equal("IDE0160", old.NamespaceDeclaration.Id);
        Assert.Equal(9, old.NamespaceDeclaration.Preference.Line);
        Assert.Equal("Old.cs", old.NamespaceDeclaration.Preference.Section);
        Assert.Equal(category, Origin(old.NamespaceDeclaration.SeveritySource));

        Assert.Equal("suggestion", old.UsingPlacement.Severity);
        Assert.Equal(6, old.UsingPlacement.Preference.Line);
        Assert.Equal(ChildPath + ":2 [*.cs] dotnet_diagnostic.IDE0065.severity=suggestion", Origin(old.UsingPlacement.SeveritySource));
        Assert.Same(plain.ModifierOrder.Order, old.ModifierOrder.Order);
    }

    /// <summary>
    /// The value picks the check, and only that check's own line, the Style line, the line for all analyzers and the
    /// preference's suffix set its severity, in that order.
    /// </summary>
    /// <param name="preference">The preference line.</param>
    /// <param name="severity">A severity line beside it, or empty.</param>
    /// <param name="expected">The check that is on, or "off".</param>
    [Theory]
    [InlineData("csharp_style_namespace_declarations = file_scoped:error", "dotnet_diagnostic.IDE0160.severity = none", "IDE0161 FileScopedNamespace error suffix")]
    [InlineData("csharp_style_namespace_declarations = block_scoped:error", "dotnet_diagnostic.IDE0160.severity = warning", "IDE0160 BlockScopedNamespace warning suffix")]
    [InlineData("csharp_style_namespace_declarations = file_scoped:error", "dotnet_diagnostic.IDE0161.severity = none", "off")]
    [InlineData("csharp_style_namespace_declarations = file_scoped:none", "dotnet_diagnostic.IDE0161.severity = error", "off")]
    [InlineData("csharp_style_namespace_declarations = file_scoped", "", "off")]
    [InlineData("csharp_style_namespace_declarations = unset", "dotnet_diagnostic.IDE0161.severity = error", "off")]
    [InlineData("", "dotnet_analyzer_diagnostic.category-Style.severity = error", "off")]
    [InlineData("csharp_using_directive_placement = inside_namespace:warning", "", "IDE0065 UsingsInsideNamespace warning suffix")]
    [InlineData("csharp_using_directive_placement = outside_namespace:silent", "dotnet_analyzer_diagnostic.category-Style.severity = error", "IDE0065 UsingsOutsideNamespace error")]
    [InlineData("csharp_using_directive_placement = outside_namespace_ignoring_aliases", "dotnet_analyzer_diagnostic.severity = warning", "IDE0065 UsingsOutsideNamespaceIgnoringAliases warning")]
    [InlineData("csharp_preferred_modifier_order = public,static:suggestion", "dotnet_diagnostic.IDE0036.severity = default", "IDE0036 ModifiersInOrder suggestion suffix")]
    public void TheValuePicksTheCheckAndItsSeverity(string preference, string severity, string expected)
    {
        var options = Style("[*.cs]\n" + preference + "\n" + severity + "\n").ForFile("/repo/A.cs");

        Assert.Equal(expected, Told(options));
    }

    /// <summary>
    /// Only the setting marks a file as generated, and it does so ahead of a value that cannot be read.
    /// </summary>
    [Fact]
    public void AFileMarkedAsGeneratedHasNoChecks()
    {
        var style = Style("[*.cs]\n" + Usings + " = outside_namespace:error\n[Made.cs]\ngenerated_code = true\n" + Namespaces + " = file\n");

        Assert.True(style.ForFile("/repo/Made.cs").AreAllOff);
        Assert.NotNull(style.ForFile("/repo/Form.Designer.cs").UsingPlacement);
    }

    /// <summary>
    /// A list may leave modifiers out and may name the language's newer ones.
    /// </summary>
    [Fact]
    public void ModifiersTheListLeavesOutComeAfterItAndPartialComesLast()
    {
        var style = Style("[*.cs]\n" + Modifiers + " = partial, public , static,required,file,closed:error\n");

        var order = style.ForFile("/repo/A.cs").ModifierOrder.Order;

        Assert.True(order.RankOf(SyntaxKind.PublicKeyword) < order.RankOf(SyntaxKind.StaticKeyword));
        Assert.True(order.RankOf(SyntaxKind.StaticKeyword) < order.RankOf(SyntaxKind.ClosedKeyword));
        Assert.True(order.RankOf(SyntaxKind.ClosedKeyword) < order.RankOf(SyntaxKind.ReadOnlyKeyword));
        Assert.Equal(order.RankOf(SyntaxKind.ReadOnlyKeyword), order.RankOf(SyntaxKind.AsyncKeyword));
        Assert.True(order.RankOf(SyntaxKind.AsyncKeyword) < order.RankOf(SyntaxKind.PartialKeyword));
    }

    /// <summary>
    /// A misspelled word is told with its file, line and key.
    /// </summary>
    /// <param name="key">The key at fault.</param>
    /// <param name="value">Its value.</param>
    [Theory]
    [InlineData("csharp_style_namespace_declarations", "FILE_SCOPED:error")]
    [InlineData("csharp_using_directive_placement", "outside:error")]
    [InlineData("csharp_using_directive_placement", "outside_namespace:eror")]
    [InlineData("csharp_preferred_modifier_order", "public,statik,readonly")]
    [InlineData("dotnet_diagnostic.IDE0036.severity", "eror")]
    public void AValueThatCannotBeReadIsNamed(string key, string value)
    {
        _refused = Style("[*.cs]\n" + Modifiers + " = public,static\n[A.cs]\n" + key + " = " + value + "\n");

        var exception = Assert.Throws<AnalysisNotReadyException>(ResolveRefused);

        Assert.Equal(RootPath + ", line 4: the value of " + key + " cannot be read.", exception.Message);
    }

    private object ResolveRefused()
    {
        return _refused.ForFile("/repo/A.cs");
    }
}