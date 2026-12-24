using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The places are the ones the SDK reports for IDE2000, each as the empty lines of its run.
/// </summary>
public sealed class MultipleBlankLinesTests
{
    private static SyntaxTree Parse(string text)
    {
        return CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static List<string> RunsOf(string text)
    {
        var runs = new List<string>();

        foreach(var span in MultipleBlankLines.Find(Parse(text)))
        {
            runs.Add(span.StartLine + ":" + span.StartColumn + "-" + span.EndLine + ":" + span.EndColumn);
        }

        return runs;
    }

    /// <summary>
    /// A run is reported from its first empty line to its last, at the start and the end of a file too, and neither a
    /// single empty line nor the final line break is one.
    /// </summary>
    /// <param name="newLine">The line break the file is written with.</param>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void EachRunOfBlankLinesIsOnePlace(string newLine)
    {
        var lines = new string[]
        {
            "", "",
            "class A",
            "{",
            "    int a;",
            "", "",
            "    // note",
            "", "    ", "\t",
            "    int b;",
            "",
            "    int c;",
            "}",
            "", "", ""
        };

        var runs = RunsOf(string.Join(newLine, lines));

        Assert.Equal(new string[] { "1:1-2:1", "6:1-7:1", "16:1-17:1" }, runs);
    }

    /// <summary>
    /// As the SDK reports: a line of spaces or tabs ends a run, and only the first run ahead of a token counts. It also
    /// reports a single empty line after a documentation comment written with stars, and nothing in a file the parser has
    /// an error or a warning for.
    /// </summary>
    /// <param name="between">What stands between two statements, from line 6 of the file.</param>
    /// <param name="expected">The places reported.</param>
    [Theory]
    [InlineData("    \n\t\n", "")]
    [InlineData("\n    \n\n", "")]
    [InlineData("    \n\n\n", "7:1-8:1")]
    [InlineData("\n\n    \n", "6:1-7:1")]
    [InlineData("\n\n        // note\n\n\n", "6:1-7:1")]
    [InlineData("\n\n#if NEVER\n        M();\n#endif\n\n\n", "6:1-7:1")]
    [InlineData("\n\n        M();\n\n\n", "6:1-7:1; 9:1-10:1")]
    [InlineData("        /** note */\n\n", "7:1-7:1")]
    [InlineData("\n\n        M()\n", "")]
    [InlineData("#warning look\n\n\n", "")]
    public void OnlyWhatTheSdkReportsIsAPlace(string between, string expected)
    {
        var text = "class A\n{\n    void M()\n    {\n        M();\n" + between + "        M();\n    }\n}\n";

        var runs = RunsOf(text);

        Assert.Equal(expected, string.Join("; ", runs));
    }

    /// <summary>
    /// Empty lines inside a literal, a comment or code the compiler leaves out are not blank lines of the code; the run
    /// after a directive is.
    /// </summary>
    [Fact]
    public void LinesThatOnlyLookBlankAreLeftAlone()
    {
        var text = string.Join("\n", new string[]
        {
            "/** documentation", "", "", "*/",
            "class A",
            "{",
            "    /* comment", "", "", "    */",
            "    string verbatim = @\"a", "", "", "b\";",
            "    string raw = \"\"\"", "        a", "", "", "        \"\"\";",
            "    string interpolated = $\"\"\"", "        {1}", "", "", "        \"\"\";",
            "#if NEVER", "", "", "    int left;", "", "",
            "#endif", "", "",
            "}"
        });

        var runs = RunsOf(text);

        Assert.Equal(new string[] { "32:1-33:1" }, runs);
    }

    /// <summary>
    /// Removing the statement that separated two blank lines makes a run the change touched; an edit beside an old run
    /// does not.
    /// </summary>
    [Fact]
    public void TheRunIsTouchedByAChangeInsideItAndNotBesideIt()
    {
        var text = "class A\n{\n    void M()\n    {\n        M();\n\n\n        M();\n    }\n}\n";
        var runs = MultipleBlankLines.Find(Parse(text));

        var span = Assert.Single(runs);

        Assert.Single(KeptAfter(span, LineRange.ForRemovalAfter(6)));
        Assert.Empty(KeptAfter(span, LineRange.ForLines(5, 5)));
        Assert.Empty(KeptAfter(span, LineRange.ForLines(8, 8)));
        Assert.Empty(KeptAfter(span, LineRange.ForRemovalAfter(7)));
    }

    private static IReadOnlyList<Finding> KeptAfter(SourceSpan span, LineRange change)
    {
        var finding = new Finding { File = "A.cs", Reach = ArtifactReach.OfSpan(span) };
        var file = new ChangedFile { Path = "A.cs", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { change } };

        return ReachFilter.Keep(new Finding[] { finding }, file);
    }
}