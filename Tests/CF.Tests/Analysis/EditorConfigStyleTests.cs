using CF.Analysis.Style;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The answers are the ones the SDK's IDE2000 analyzer gives for the same files.
/// </summary>
public sealed class EditorConfigStyleTests
{
    private static string Option { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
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
    /// A report can name the line that turns the check on and the line that gives the severity.
    /// </summary>
    [Fact]
    public void TheUsualSettingsNameTheLineOfThePreferenceAndOfTheSeverity()
    {
        var style = Style("root = true\n[*.cs]\ndotnet_analyzer_diagnostic.category-Style.severity = error\nindent_size = 4\n# blank lines\n"
            + Option + " = false:warning # a note\n[*.json]\n" + Option + " = true\n");

        var option = style.ForFile("/repo/A.cs").MultipleBlankLines;

        Assert.Equal("error", option.Severity);
        Assert.Equal(RootPath + ":6 [*.cs] " + Option + "=false:warning", Origin(option.Preference));
        Assert.Equal(RootPath + ":3 [*.cs] dotnet_analyzer_diagnostic.category-Style.severity=error", Origin(option.SeveritySource));
        Assert.Null(style.ForFile("/repo/a.txt").MultipleBlankLines);
    }

    /// <summary>
    /// Two lines with the same value are told apart by the section each file matches.
    /// </summary>
    [Fact]
    public void TwoFilesOfOneFolderEachGetTheirOwnLine()
    {
        var style = Style("[*.cs]\n" + Option + " = false:warning\n[Special.cs]\n" + Option + " = false:warning\n");

        var plain = style.ForFile("/repo/Plain.cs").MultipleBlankLines;
        var special = style.ForFile("/repo/Special.cs").MultipleBlankLines;

        Assert.Equal(2, plain.Preference.Line);
        Assert.Equal("Special.cs", special.Preference.Section);
        Assert.Equal(4, special.Preference.Line);
        Assert.Same(special.Preference, special.SeveritySource);
    }

    /// <summary>
    /// An "unset" severity of the rule's own line leaves the outer one, as the compiler does.
    /// </summary>
    [Fact]
    public void AChildFileOverridesUnsetsOrStartsOver()
    {
        var root = "root = true\n[*.cs]\n" + Option + " = false:warning\ndotnet_diagnostic.IDE2000.severity = error\n";

        var overridden = Style(root, "[*.cs]\ndotnet_diagnostic.ide2000.severity = suggestion\n").ForFile("/repo/child/A.cs").MultipleBlankLines;
        var unsetPreference = Style(root, "[*.cs]\n" + Option + " = UNSET\n").ForFile("/repo/child/A.cs").MultipleBlankLines;
        var unsetSeverity = Style(root, "[*.cs]\ndotnet_diagnostic.IDE2000.severity = unset\n").ForFile("/repo/child/A.cs").MultipleBlankLines;
        var startedOver = Style(root, "root = true\n[*.cs]\nindent_size = 2\n").ForFile("/repo/child/A.cs").MultipleBlankLines;

        Assert.Equal("suggestion", overridden.Severity);
        Assert.Equal(ChildPath, overridden.SeveritySource.File);
        Assert.Null(unsetPreference);
        Assert.Equal(4, unsetSeverity.SeveritySource.Line);
        Assert.Null(startedOver);
    }

    /// <summary>
    /// "generated_code = true" turns the check off before the preference is read; a nearer "false" or "unset" turns it
    /// on again.
    /// </summary>
    [Fact]
    public void GeneratedCodeIsNotCheckedUntilANearerLineSaysOtherwise()
    {
        var root = "root = true\n[*.cs]\n" + Option + " = false:error\n[Broken.cs]\n" + Option + " = flase\n"
            + "[{Made,Kept,Reset,Broken}.cs]\nGenerated_Code = TRUE\n";
        var style = Style(root, "[Kept.cs]\ngenerated_code = false\n[Reset.cs]\ngenerated_code = unset\n");

        Assert.Null(style.ForFile("/repo/Made.cs").MultipleBlankLines);
        Assert.Null(style.ForFile("/repo/Broken.cs").MultipleBlankLines);
        Assert.Null(style.ForFile("/repo/child/Made.cs").MultipleBlankLines);
        Assert.Equal("error", style.ForFile("/repo/Plain.cs").MultipleBlankLines.Severity);
        Assert.Equal("error", style.ForFile("/repo/child/Kept.cs").MultipleBlankLines.Severity);
        Assert.Equal("error", style.ForFile("/repo/child/Reset.cs").MultipleBlankLines.Severity);
    }

    /// <summary>
    /// Only the lines ahead of the first section can stop the search upwards.
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="expected">Whether it is a root.</param>
    [Theory]
    [InlineData("# top\nRoot = TRUE # stop here\n[*]\n", true)]
    [InlineData("root = true\nroot = false\n", false)]
    [InlineData("[*]\nroot = true\n", false)]
    public void RootIsReadAheadOfTheFirstSectionOnly(string text, bool expected)
    {
        Assert.Equal(expected, EditorConfigStyle.IsRoot(text));
    }

    /// <summary>
    /// The rule's own line, then the Style line, then the line for all analyzers, then the preference.
    /// </summary>
    /// <param name="preference">The value of the preference.</param>
    /// <param name="severities">The severity lines beside it.</param>
    /// <param name="expected">The severity of the check, or empty when it is off.</param>
    [Theory]
    [InlineData("false:error", "dotnet_diagnostic.IDE2000.severity = warning\ndotnet_analyzer_diagnostic.category-Style.severity = suggestion", "warning")]
    [InlineData("false:error", "dotnet_analyzer_diagnostic.category-Style.severity = warning\ndotnet_analyzer_diagnostic.severity = error", "warning")]
    [InlineData("false:error", "dotnet_analyzer_diagnostic.severity = warning", "warning")]
    [InlineData("false:silent", "dotnet_analyzer_diagnostic.category-Style.severity = error", "error")]
    [InlineData("false:warning", "dotnet_diagnostic.IDE2000.severity = default\ndotnet_analyzer_diagnostic.category-Style.severity = error", "warning")]
    [InlineData("false", "", "")]
    [InlineData("false:error", "dotnet_diagnostic.IDE2000.severity = none", "")]
    [InlineData("false:none", "dotnet_diagnostic.IDE2000.severity = error", "")]
    [InlineData("true", "dotnet_diagnostic.IDE2000.severity = error", "")]
    public void TheMostSpecificSeverityDecides(string preference, string severities, string expected)
    {
        var text = "[*.cs]\n" + Option + " = " + preference + "\n" + severities + "\n";

        var option = Style(text).ForFile("/repo/A.cs").MultipleBlankLines;

        var severity = option == null ? "" : option.Severity;

        Assert.Equal(expected, severity);
    }

    /// <summary>
    /// A misspelled word that would decide the check is reported, never guessed.
    /// </summary>
    /// <param name="preference">The value of the preference.</param>
    /// <param name="severity">A further line, or empty.</param>
    [Theory]
    [InlineData("flase:error", "")]
    [InlineData("false:Error", "")]
    [InlineData("false", "dotnet_diagnostic.IDE2000.severity = eror")]
    public void AValueThatCannotBeReadIsNeitherOnNorOff(string preference, string severity)
    {
        _refused = Style("[*.cs]\n" + Option + " = " + preference + "\n" + severity + "\n");

        var exception = Assert.Throws<AnalysisNotReadyException>(ResolveRefused);

        var line = severity.Length == 0 ? 2 : 3;

        Assert.Contains(RootPath + ", line " + line + ": ", exception.Message);
    }

    private object ResolveRefused()
    {
        return _refused.ForFile("/repo/A.cs").MultipleBlankLines;
    }
}