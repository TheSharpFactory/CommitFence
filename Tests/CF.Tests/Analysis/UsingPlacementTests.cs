using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The places are the ones the SDK reports for IDE0065: the whole directive, whichever severity the preference carries.
/// </summary>
public sealed class UsingPlacementTests
{
    /// <summary>
    /// Every directive in a namespace is asked to go outside, in the order of the file; an alias may stay where the
    /// preference says so.
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="all">The places when every directive counts.</param>
    /// <param name="withoutAliases">The places when an alias may stay.</param>
    [Theory]
    [InlineData("namespace A\n{\n    using System;\n    using static System.Math;\n    using Text = System.String;\n}\n", "3:5-3:18; 4:5-4:30; 5:5-5:32", "3:5-3:18; 4:5-4:30")]
    [InlineData("#line 90 \"other.cs\"\r\nnamespace A;\r\n\r\n/* a */ using System\r\n    .IO; // b\r\n\r\nclass C { }\r\n", "4:9-5:9", "4:9-5:9")]
    [InlineData("using System;\n\nnamespace A\n{\n    using System.IO;\n\n    namespace B\n    {\n        using X = System.Int32;\n    }\n}\n\nnamespace C { using System.Text; }\n", "5:5-5:21; 9:9-9:32; 13:15-13:33", "5:5-5:21; 13:15-13:33")]
    [InlineData("System.Console.WriteLine();\n\nnamespace A\n{\n    using System;\n}\n", "5:5-5:18", "5:5-5:18")]
    public void ADirectiveInsideANamespaceIsMarked(string text, string all, string withoutAliases)
    {
        Assert.Equal(all, Told(text, StylePreference.UsingsOutsideNamespace));
        Assert.Equal(withoutAliases, Told(text, StylePreference.UsingsOutsideNamespaceIgnoringAliases));
        Assert.Equal("", Told(text, StylePreference.UsingsInsideNamespace));
    }

    /// <summary>
    /// The other way every directive above the only namespace is asked to go inside, except a global one.
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="expected">The places.</param>
    [Theory]
    [InlineData("using System;\nusing static System.Math;\nusing Text = System.String;\n\nnamespace A\n{\n    using System.IO;\n}\n", "1:1-1:14; 2:1-2:26; 3:1-3:28")]
    [InlineData("global using System.IO;\nusing System;\n\nnamespace A.B;\n\nclass C { }\n", "2:1-2:14")]
    public void ADirectiveAboveTheOnlyNamespaceIsMarkedWhenInsideIsAskedFor(string text, string expected)
    {
        Assert.Equal(expected, Told(text, StylePreference.UsingsInsideNamespace));
    }

    /// <summary>
    /// A directive that code outside the namespace may need, or that would have to go into more than one, stays.
    /// </summary>
    /// <param name="text">The file.</param>
    [Theory]
    [InlineData("using System;\n\n[assembly: CLSCompliant(false)]\n\nnamespace A;\n")]
    [InlineData("using System;\n\n[module: CLSCompliant(false)]\n\nnamespace A\n{\n}\n")]
    [InlineData("extern alias Other;\nusing Other::Team;\n\nnamespace A\n{\n}\n")]
    [InlineData("using System;\n\nConsole.WriteLine();\n\nnamespace A\n{\n}\n")]
    [InlineData("using System;\n\nnamespace A\n{\n}\n\nclass C { }\n")]
    [InlineData("using System;\n\nclass C { }\n")]
    [InlineData("using System;\n\nnamespace A\n{\n}\n\nnamespace B\n{\n}\n")]
    [InlineData("using System;\n\nnamespace A\n{\n    class C { }\n\n    namespace B\n    {\n    }\n}\n")]
    public void ADirectiveThatCannotGoInsideIsLeftAlone(string text)
    {
        Assert.Equal("", Told(text, StylePreference.UsingsInsideNamespace));
    }

    /// <summary>
    /// The statement and the declaration that dispose of something share only the word.
    /// </summary>
    [Fact]
    public void AUsingInAMethodIsNotADirective()
    {
        var text = "global using System.IO;\n\nnamespace A;\n\nclass C\n{\n    void M()\n    {\n        using(var a = new MemoryStream())\n        {\n        }\n\n        using var b = new MemoryStream();\n    }\n}\n";

        Assert.Equal("", Told(text, StylePreference.UsingsOutsideNamespace));
        Assert.Equal("", Told(text, StylePreference.UsingsInsideNamespace));
    }

    private static string Told(string text, StylePreference choice)
    {
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
        var told = new List<string>();

        foreach(var match in UsingPlacement.Find(tree, new StyleOption { Choice = choice, HasVisibleSuffix = true }))
        {
            Assert.Equal(Written(match.Location), Written(match.Reach));
            told.Add(Written(match.Location));
        }

        return string.Join("; ", told);
    }

    private static string Written(SourceSpan span)
    {
        return span.StartLine + ":" + span.StartColumn + "-" + span.EndLine + ":" + span.EndColumn;
    }
}