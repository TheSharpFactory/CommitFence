using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The answers are the ones the SDK's build gives for the same settings, except where a preference is absent or cannot
/// be read: the SDK then falls back to a default of its own.
/// </summary>
public sealed class BodyOptionsTests
{
    private static string Key { get; } = "csharp_style_expression_bodied_";
    private static string RootPath { get; } = "/repo/.editorconfig";
    private static string ChildPath { get; } = "/repo/child/.editorconfig";

    private EditorConfigStyle _refused;

    private static EditorConfigStyle Style(string root, string child)
    {
        return new EditorConfigStyle(new ProjectFileText[] { new ProjectFileText(RootPath, root), new ProjectFileText(ChildPath, child) });
    }

    /// <summary>
    /// The checks for a file under one section, whose lines are parted by "|".
    /// </summary>
    private static StyleOptions Resolve(string lines)
    {
        return Style("[*.cs]\n" + lines.Replace('|', '\n') + "\n", "").ForFile("/repo/A.cs");
    }

    private static string Origin(StyleSetting setting)
    {
        return setting.File + ":" + setting.Line + " [" + setting.Section + "] " + setting.Key + "=" + setting.Value;
    }

    /// <summary>
    /// The checks that are on, each with the severity's initial, "+" for a visible suffix, and its form.
    /// </summary>
    private static string Told(BodyOptions bodies)
    {
        var told = new List<string>();
        var options = new StyleOption[]
        {
            bodies.Constructors, bodies.Methods, bodies.Conversions, bodies.Operators, bodies.Properties, bodies.Indexers,
            bodies.Accessors, bodies.Lambdas, bodies.LocalFunctions
        };

        foreach(var option in options)
        {
            if(option != null)
                told.Add(option.Id + " " + option.Severity + (option.HasVisibleSuffix ? "+ " : " ") + option.Choice);
        }

        return string.Join(", ", told);
    }

    /// <summary>
    /// Each of the eight preferences reaches the check named after it, in the form and with the severity it sets.
    /// </summary>
    [Fact]
    public void EachPreferenceTurnsOnItsOwnCheck()
    {
        var bodies = Resolve(Key + "methods = false:error|" + Key + "constructors = true:warning|" + Key + "operators = when_on_single_line:suggestion|"
            + Key + "local_functions = false:warning|" + Key + "properties = true:error|" + Key + "indexers = false:suggestion|"
            + Key + "accessors = when_on_single_line:error|" + Key + "lambdas = true:suggestion").Bodies;

        Assert.Equal("IDE0021 warning+ ExpressionBody, IDE0022 error+ BlockBody, IDE0023 suggestion+ SingleLineExpressionBody, "
            + "IDE0024 suggestion+ SingleLineExpressionBody, IDE0025 error+ ExpressionBody, IDE0026 suggestion+ BlockBody, "
            + "IDE0027 error+ SingleLineExpressionBody, IDE0053 suggestion+ ExpressionBody, IDE0061 warning+ BlockBody", Told(bodies));
    }

    /// <summary>
    /// The two kinds of operators share the preference's line, and each has a severity line of its own, here from a
    /// nearer file.
    /// </summary>
    [Fact]
    public void ConversionsAndOtherOperatorsHaveTheirOwnSeverity()
    {
        var root = "[*.cs]\n" + Key + "operators = false:error\ndotnet_diagnostic.IDE0024.severity = warning\n";
        var style = Style(root, "[Old.cs]\ndotnet_diagnostic.IDE0023.severity = suggestion\ndotnet_diagnostic.IDE0024.severity = none\n");

        var plain = style.ForFile("/repo/child/A.cs").Bodies;
        var old = style.ForFile("/repo/child/Old.cs").Bodies;

        var preference = RootPath + ":2 [*.cs] " + Key + "operators=false:error";

        Assert.Equal("IDE0023 error+ BlockBody, IDE0024 warning+ BlockBody", Told(plain));
        Assert.Equal(preference, Origin(plain.Conversions.SeveritySource));
        Assert.Equal(preference, Origin(plain.Operators.Preference));
        Assert.Equal(RootPath + ":3 [*.cs] dotnet_diagnostic.IDE0024.severity=warning", Origin(plain.Operators.SeveritySource));

        Assert.Equal("IDE0023 suggestion+ BlockBody", Told(old));
        Assert.Equal(preference, Origin(old.Conversions.Preference));
        Assert.Equal(ChildPath + ":2 [Old.cs] dotnet_diagnostic.IDE0023.severity=suggestion", Origin(old.Conversions.SeveritySource));
    }

    /// <summary>
    /// The check's own line, the Style line, the line for all analyzers and the suffix set the severity, in that order.
    /// Lambdas also need a suffix that reports.
    /// </summary>
    /// <param name="lines">The lines of the section.</param>
    /// <param name="expected">The checks that are on.</param>
    [Theory]
    [InlineData("csharp_style_expression_bodied_methods = false|dotnet_diagnostic.IDE0022.severity = error|dotnet_analyzer_diagnostic.category-Style.severity = none", "IDE0022 error BlockBody")]
    [InlineData("csharp_style_expression_bodied_methods = true:silent|dotnet_analyzer_diagnostic.category-Style.severity = warning", "IDE0022 warning ExpressionBody")]
    [InlineData("csharp_style_expression_bodied_methods = true:error|dotnet_analyzer_diagnostic.severity = suggestion", "IDE0022 suggestion+ ExpressionBody")]
    [InlineData("csharp_style_expression_bodied_lambdas = true:suggestion|dotnet_diagnostic.IDE0053.severity = error", "IDE0053 error+ ExpressionBody")]
    [InlineData("csharp_style_expression_bodied_lambdas = false:warning|dotnet_diagnostic.IDE0053.severity = default", "IDE0053 warning+ BlockBody")]
    public void TheNearestSeverityCounts(string lines, string expected)
    {
        Assert.Equal(expected, Told(Resolve(lines).Bodies));
    }

    /// <summary>
    /// A file without a body check shares one object, whether nothing asks for a check or something turns it off. What a
    /// check that is off would have asked for need not be readable.
    /// </summary>
    /// <param name="lines">The lines of the section.</param>
    [Theory]
    [InlineData("dotnet_diagnostic.IDE0022.severity = error|dotnet_analyzer_diagnostic.category-Style.severity = error")]
    [InlineData("csharp_style_expression_bodied_methods = false:error|csharp_style_expression_bodied_methods = unset|dotnet_diagnostic.IDE0022.severity = error")]
    [InlineData("csharp_style_expression_bodied_methods = false:none|dotnet_diagnostic.IDE0022.severity = error")]
    [InlineData("csharp_style_expression_bodied_methods = false")]
    [InlineData("csharp_style_expression_bodied_lambdas = true:suggestion|dotnet_diagnostic.IDE0053.severity = none")]
    [InlineData("csharp_style_expression_bodied_lambdas = true|dotnet_diagnostic.IDE0053.severity = error")]
    [InlineData("csharp_style_expression_bodied_lambdas = true:silent|dotnet_analyzer_diagnostic.category-Style.severity = error")]
    [InlineData("csharp_style_expression_bodied_properties = true:error|dotnet_diagnostic.IDE0025.severity = none")]
    [InlineData("csharp_style_expression_bodied_methods = never:eror|dotnet_diagnostic.IDE0022.severity = none")]
    [InlineData("csharp_style_expression_bodied_operators = never:error|dotnet_diagnostic.IDE0023.severity = none|dotnet_diagnostic.IDE0024.severity = silent")]
    [InlineData("csharp_style_expression_bodied_methods = never:error|generated_code = true")]
    public void AFileWithoutABodyCheckSharesOneObject(string lines)
    {
        var options = Resolve(lines);

        Assert.Same(BodyOptions.AllOff, options.Bodies);
        Assert.True(options.AreAllOff);
    }

    /// <summary>
    /// A property preference whose check is turned off still decides over its getter, if its suffix reports and it can
    /// be read.
    /// </summary>
    /// <param name="property">The value of the property preference.</param>
    /// <param name="severity">The severity line of its check.</param>
    /// <param name="expected">The form that is kept, or empty.</param>
    [Theory]
    [InlineData("true:error", "dotnet_diagnostic.IDE0025.severity = none", "ExpressionBody")]
    [InlineData("when_on_single_line:suggestion", "dotnet_diagnostic.IDE0025.severity = silent", "SingleLineExpressionBody")]
    [InlineData("false:error", "dotnet_diagnostic.IDE0025.severity = none", "BlockBody")]
    [InlineData("true:error", "dotnet_analyzer_diagnostic.category-Style.severity = none", "ExpressionBody")]
    [InlineData("true:none", "dotnet_diagnostic.IDE0025.severity = error", "")]
    [InlineData("true:silent", "", "")]
    [InlineData("true", "dotnet_diagnostic.IDE0025.severity = none", "")]
    [InlineData("unset", "", "")]
    [InlineData("yes:error", "dotnet_diagnostic.IDE0025.severity = none", "")]
    public void APropertyThatIsTurnedOffKeepsItsPriority(string property, string severity, string expected)
    {
        var bodies = Resolve(Key + "accessors = false:error|dotnet_diagnostic.IDE0027.severity = warning|" + Key + "properties = " + property + "|" + severity).Bodies;

        Assert.Equal("IDE0027 warning+ BlockBody", Told(bodies));
        Assert.Equal(expected, bodies.PropertyPriority.ToString());
        Assert.Null(bodies.IndexerPriority);
    }

    /// <summary>
    /// Properties and indexers keep a priority apart from each other, and only while their own check is off.
    /// </summary>
    [Fact]
    public void AMemberCheckThatIsOnNeedsNoPriority()
    {
        var bodies = Resolve(Key + "accessors = true:error|" + Key + "properties = true:error|" + Key + "indexers = true:error|dotnet_diagnostic.IDE0026.severity = none").Bodies;

        Assert.Equal("IDE0025 error+ ExpressionBody, IDE0027 error+ ExpressionBody", Told(bodies));
        Assert.Null(bodies.PropertyPriority);
        Assert.Equal(StylePreference.ExpressionBody, bodies.IndexerPriority);
    }

    /// <summary>
    /// Braces are allowed in every version of C#, so only a wish for an arrow needs the project's.
    /// </summary>
    /// <param name="lines">The lines of the section.</param>
    /// <param name="expected">Whether the version matters.</param>
    [Theory]
    [InlineData("csharp_style_expression_bodied_methods = false:error|csharp_style_expression_bodied_accessors = false:error", false)]
    [InlineData("csharp_style_expression_bodied_methods = false:error|csharp_style_expression_bodied_local_functions = when_on_single_line:error", true)]
    [InlineData("csharp_style_expression_bodied_accessors = false:error|csharp_style_expression_bodied_indexers = true:error|dotnet_diagnostic.IDE0026.severity = none", true)]
    [InlineData("csharp_style_expression_bodied_methods = false:error|csharp_style_expression_bodied_indexers = true:error|dotnet_diagnostic.IDE0026.severity = none", false)]
    public void OnlyAnArrowNeedsTheLanguageVersion(string lines, bool expected)
    {
        Assert.Equal(expected, Resolve(lines).Bodies.NeedsLanguageVersion);
    }

    /// <summary>
    /// A misspelled word of a check that is on is told with its file, line and key. One operator check is enough.
    /// </summary>
    /// <param name="key">The key at fault.</param>
    /// <param name="value">Its value.</param>
    [Theory]
    [InlineData("csharp_style_expression_bodied_operators", "never:error")]
    [InlineData("csharp_style_expression_bodied_operators", "false:eror")]
    [InlineData("csharp_style_expression_bodied_lambdas", "true:eror")]
    [InlineData("dotnet_diagnostic.IDE0022.severity", "eror")]
    public void AValueThatCannotBeReadIsNamed(string key, string value)
    {
        _refused = Style("[*.cs]\n" + Key + "methods = false:error\ndotnet_diagnostic.IDE0023.severity = none\n[A.cs]\n" + key + " = " + value + "\n", "");

        var exception = Assert.Throws<AnalysisNotReadyException>(ResolveRefused);

        Assert.Equal(RootPath + ", line 5: the value of " + key + " cannot be read.", exception.Message);
    }

    private object ResolveRefused()
    {
        return _refused.ForFile("/repo/A.cs");
    }
}