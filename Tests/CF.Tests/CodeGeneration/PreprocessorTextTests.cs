using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for preprocessor directives (Preprocessor.cs): always at the left margin.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class PreprocessorTextTests
{
    /// <summary>
    /// Symbol and conditional directives are written at the left margin, whatever the indentation.
    /// </summary>
    [Fact]
    public void SymbolAndConditionalDirectivesAreWrittenAtTheLeftMargin()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Indent();
        CSharpFile.Define("TRACE_ON");
        CSharpFile.Undefine("LEGACY_MODE");
        CSharpFile.IfDirective("DEBUG && !BROWSER");
        CSharpFile.ElifDirective("NET10_0_OR_GREATER");
        CSharpFile.ElseDirective();
        CSharpFile.EndIfDirective();

        var expected = ExpectedText.Lines(
            "#define TRACE_ON",
            "#undef LEGACY_MODE",
            "#if DEBUG && !BROWSER",
            "#elif NET10_0_OR_GREATER",
            "#else",
            "#endif");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The nullable, warning, error and line directives write their keyword and their text.
    /// </summary>
    [Fact]
    public void NullableWarningErrorAndLineDirectivesWriteTheirText()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Nullable("enable warnings");
        CSharpFile.WarningDirective("check this soon");
        CSharpFile.ErrorDirective("do not build this");
        CSharpFile.LineDirective("200 \"Original.cs\"");

        var expected = ExpectedText.Lines(
            "#nullable enable warnings",
            "#warning check this soon",
            "#error do not build this",
            "#line 200 \"Original.cs\"");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A pragma warning writes its action and its codes; with no codes it covers every warning and writes no trailing space.
    /// </summary>
    [Fact]
    public void APragmaWarningWritesItsActionAndItsCodes()
    {
        CSharpFile.Start(4);
        CSharpFile.PragmaWarningDisable("CS0168, CS0219");
        CSharpFile.PragmaWarningRestore("CS1591");
        CSharpFile.PragmaWarningDisable(string.Empty);
        CSharpFile.PragmaWarningRestore(null);

        var expected = ExpectedText.Lines(
            "#pragma warning disable CS0168, CS0219",
            "#pragma warning restore CS1591",
            "#pragma warning disable",
            "#pragma warning restore");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}