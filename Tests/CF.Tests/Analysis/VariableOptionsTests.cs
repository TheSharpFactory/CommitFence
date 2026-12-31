using CF.Analysis.Style;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The answers are the ones the SDK gives for the same settings, except where a preference is absent or cannot be read:
/// the SDK then falls back to a default of its own.
/// </summary>
public sealed class VariableOptionsTests
{
    private static string BuiltIn { get; } = "csharp_style_var_for_built_in_types";
    private static string Apparent { get; } = "csharp_style_var_when_type_is_apparent";
    private static string Elsewhere { get; } = "csharp_style_var_elsewhere";
    private static string VarSeverity { get; } = "dotnet_diagnostic.IDE0007.severity";
    private static string TypeSeverity { get; } = "dotnet_diagnostic.IDE0008.severity";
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

    private static string Told(StyleOption option)
    {
        if(option == null)
            return "off";

        return option.Id + " " + option.Severity + (option.HasVisibleSuffix ? "+ " : " ") + option.Choice;
    }

    /// <summary>
    /// The checks for built-in types, for apparent types and for the rest, in this order, "+" for a visible suffix.
    /// </summary>
    private static string Told(VariableOptions variables)
    {
        return Told(variables.BuiltIn) + ", " + Told(variables.Apparent) + ", " + Told(variables.Elsewhere);
    }

    /// <summary>
    /// One file can ask for "var" in one place and for the type in another. Each ID's severity line reaches only the
    /// preferences that ask for its direction.
    /// </summary>
    [Fact]
    public void ASeverityLineCountsForItsOwnDirectionOnly()
    {
        var preferences = BuiltIn + " = false:warning|" + Apparent + " = true:error|" + Elsewhere + " = false:suggestion";

        var plain = Resolve(preferences).Variables;
        var raised = Resolve(preferences + "|" + TypeSeverity + " = error").Variables;
        var withoutVar = Resolve(preferences + "|" + VarSeverity + " = none").Variables;
        var withoutTypes = Resolve(preferences + "|" + TypeSeverity + " = silent").Variables;

        Assert.Equal("IDE0008 warning+ ExplicitType, IDE0007 error+ ImplicitType, IDE0008 suggestion+ ExplicitType", Told(plain));
        Assert.True(plain.WantsVar);
        Assert.True(plain.WantsExplicit);

        Assert.Equal("IDE0008 error+ ExplicitType, IDE0007 error+ ImplicitType, IDE0008 error+ ExplicitType", Told(raised));

        Assert.Equal("IDE0008 warning+ ExplicitType, off, IDE0008 suggestion+ ExplicitType", Told(withoutVar));
        Assert.False(withoutVar.WantsVar);
        Assert.True(withoutVar.WantsExplicit);

        Assert.Equal("off, IDE0007 error+ ImplicitType, off", Told(withoutTypes));
        Assert.True(withoutTypes.WantsVar);
        Assert.False(withoutTypes.WantsExplicit);
    }

    /// <summary>
    /// A nearer file replaces, unsets or silences one preference and leaves the others, and each check names the lines
    /// that decided it.
    /// </summary>
    [Fact]
    public void ANearerFileChangesOnePreferenceAndKeepsTheOrigins()
    {
        var root = "[*.cs]\n" + BuiltIn + " = true:warning\n" + Apparent + " = true:warning\n" + Elsewhere + " = true:warning\n" + VarSeverity + " = error\n";
        var child = "[*.cs]\n" + Elsewhere + " = false:suggestion\n[Old.cs]\n" + BuiltIn + " = unset\n" + Apparent + " = true:none\n";
        var style = Style(root, child);

        var outer = style.ForFile("/repo/A.cs").Variables;
        var inner = style.ForFile("/repo/child/A.cs").Variables;
        var old = style.ForFile("/repo/child/Old.cs").Variables;

        var severity = RootPath + ":5 [*.cs] " + VarSeverity + "=error";
        var elsewhere = ChildPath + ":2 [*.cs] " + Elsewhere + "=false:suggestion";

        Assert.Equal("IDE0007 error+ ImplicitType, IDE0007 error+ ImplicitType, IDE0007 error+ ImplicitType", Told(outer));

        Assert.Equal("IDE0007 error+ ImplicitType, IDE0007 error+ ImplicitType, IDE0008 suggestion+ ExplicitType", Told(inner));
        Assert.Equal(RootPath + ":2 [*.cs] " + BuiltIn + "=true:warning", Origin(inner.BuiltIn.Preference));
        Assert.Equal(severity, Origin(inner.BuiltIn.SeveritySource));
        Assert.Equal(RootPath + ":3 [*.cs] " + Apparent + "=true:warning", Origin(inner.Apparent.Preference));
        Assert.Equal(severity, Origin(inner.Apparent.SeveritySource));
        Assert.Equal(elsewhere, Origin(inner.Elsewhere.Preference));
        Assert.Same(inner.Elsewhere.Preference, inner.Elsewhere.SeveritySource);

        Assert.Equal("off, off, IDE0008 suggestion+ ExplicitType", Told(old));
        Assert.False(old.PreferBuiltInVar);
    }

    /// <summary>
    /// The ID's own line, the Style line, the line for all analyzers and the suffix set the severity, in that order. A
    /// severity turns on no preference that is missing or unset.
    /// </summary>
    /// <param name="lines">The lines of the section.</param>
    /// <param name="expected">The checks for built-in types, apparent types and the rest.</param>
    [Theory]
    [InlineData("csharp_style_var_for_built_in_types = true|dotnet_diagnostic.IDE0007.severity = warning|dotnet_diagnostic.IDE0008.severity = warning", "IDE0007 warning ImplicitType, off, off")]
    [InlineData("csharp_style_var_for_built_in_types = unset|csharp_style_var_elsewhere = false|dotnet_diagnostic.IDE0008.severity = warning", "off, off, IDE0008 warning ExplicitType")]
    [InlineData("csharp_style_var_when_type_is_apparent = TRUE : warning", "off, IDE0007 warning+ ImplicitType, off")]
    [InlineData("csharp_style_var_elsewhere = true:silent|dotnet_diagnostic.IDE0007.severity = warning", "off, off, IDE0007 warning ImplicitType")]
    [InlineData("csharp_style_var_elsewhere = false:refactoring|dotnet_analyzer_diagnostic.category-Style.severity = error", "off, off, IDE0008 error ExplicitType")]
    [InlineData("csharp_style_var_elsewhere = true|dotnet_analyzer_diagnostic.severity = suggestion", "off, off, IDE0007 suggestion ImplicitType")]
    [InlineData("csharp_style_var_elsewhere = true:error|dotnet_diagnostic.IDE0007.severity = suggestion|dotnet_analyzer_diagnostic.category-Style.severity = none", "off, off, IDE0007 suggestion+ ImplicitType")]
    [InlineData("csharp_style_var_elsewhere = true:warning|dotnet_diagnostic.IDE0007.severity = default|dotnet_analyzer_diagnostic.category-Style.severity = none", "off, off, IDE0007 warning+ ImplicitType")]
    public void TheNearestSeverityCounts(string lines, string expected)
    {
        Assert.Equal(expected, Told(Resolve(lines).Variables));
    }

    /// <summary>
    /// A file without a check that reports shares one object, whether nothing asks for one or something turns it off.
    /// </summary>
    /// <param name="lines">The lines of the section.</param>
    [Theory]
    [InlineData("dotnet_diagnostic.IDE0007.severity = error|dotnet_diagnostic.IDE0008.severity = error")]
    [InlineData("csharp_style_var_elsewhere = true:error|csharp_style_var_elsewhere = unset|dotnet_diagnostic.IDE0007.severity = error")]
    [InlineData("csharp_style_var_elsewhere = true")]
    [InlineData("csharp_style_var_for_built_in_types = true:none|dotnet_diagnostic.IDE0007.severity = error")]
    [InlineData("csharp_style_var_when_type_is_apparent = false:warning|dotnet_analyzer_diagnostic.category-Style.severity = none")]
    [InlineData("csharp_style_var_elsewhere = never:eror|generated_code = true")]
    public void AFileWithoutAVariableCheckSharesOneObject(string lines)
    {
        var options = Resolve(lines);

        Assert.Same(VariableOptions.AllOff, options.Variables);
        Assert.True(options.AreAllOff);
    }

    /// <summary>
    /// What the preference for built-in types asks for stays known while its own check is turned off and another is on.
    /// </summary>
    /// <param name="preference">The value for built-in types.</param>
    /// <param name="expected">Whether it asks for "var".</param>
    [Theory]
    [InlineData("true:none", true)]
    [InlineData("true:silent", true)]
    [InlineData("false:none", false)]
    [InlineData("unset", false)]
    public void ASilencedBuiltInPreferenceIsStillKnown(string preference, bool expected)
    {
        var options = Resolve(BuiltIn + " = " + preference + "|" + Elsewhere + " = true:warning");

        Assert.False(options.AreAllOff);
        Assert.Equal("off, off, IDE0007 warning+ ImplicitType", Told(options.Variables));
        Assert.Equal(expected, options.Variables.PreferBuiltInVar);
    }

    /// <summary>
    /// A misspelled preference or severity is told with its file, line and key.
    /// </summary>
    /// <param name="key">The key at fault.</param>
    /// <param name="value">Its value.</param>
    [Theory]
    [InlineData("csharp_style_var_for_built_in_types", "always:warning")]
    [InlineData("csharp_style_var_when_type_is_apparent", "true:eror")]
    [InlineData("dotnet_diagnostic.IDE0007.severity", "eror")]
    public void AValueThatCannotBeReadIsNamed(string key, string value)
    {
        _refused = Style("[*.cs]\n" + Elsewhere + " = true:warning\n[A.cs]\n" + key + " = " + value + "\n", "");

        var exception = Assert.Throws<AnalysisNotReadyException>(ResolveRefused);

        Assert.Equal(RootPath + ", line 4: the value of " + key + " cannot be read.", exception.Message);
    }

    private object ResolveRefused()
    {
        return _refused.ForFile("/repo/A.cs");
    }
}