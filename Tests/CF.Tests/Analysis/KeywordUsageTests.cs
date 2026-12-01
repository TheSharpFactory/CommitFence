using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// A type written with its keyword is a place where the type is used, with the keyword as its written name.
/// </summary>
public sealed class KeywordUsageTests
{
    private static List<string> UsagesOf(string text)
    {
        var walk = FixWalker.Walk(text, SourceCodeKind.Regular, new FixInput { Text = text });
        var usages = new List<string>();

        foreach(var artifact in walk.Walked.Artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "usage") == 0)
                usages.Add(Text(artifact, "target") + " as " + Text(artifact, "writtenName") + " at " + artifact.Span.StartLine + ":" + artifact.Span.StartColumn);
        }

        return usages;
    }

    private static string Text(Artifact artifact, string property)
    {
        return artifact.FindProperty(property).Value.Text;
    }

    /// <summary>
    /// A keyword names its type, in a declaration, on a type argument and before a member, and says which keyword it was.
    /// </summary>
    [Fact]
    public void AKeywordIsAPlaceOfItsTypeWithTheKeywordAsItsWrittenName()
    {
        var text = "class A\n{\n    int a;\n    uint b;\n    System.Collections.Generic.List<string> c;\n    int Parse(string s)\n    {\n        return int.Parse(s);\n    }\n}\n";

        var usages = UsagesOf(text);

        Assert.Contains("System.Int32 as int at 3:5", usages);
        Assert.Contains("System.UInt32 as uint at 4:5", usages);
        Assert.Contains("System.String as string at 5:37", usages);
        Assert.Contains("System.String as string at 6:15", usages);
        Assert.Contains("System.Int32 as int at 8:16", usages);
    }

    /// <summary>
    /// The keyword void is not a type that is used, and a keyword in a using directive is not a use.
    /// </summary>
    [Fact]
    public void VoidAndAKeywordInAUsingDirectiveAreNotPlaces()
    {
        var text = "using Number = int;\nclass A\n{\n    void M()\n    {\n    }\n}\n";

        var usages = UsagesOf(text);

        Assert.Empty(usages);
    }
}