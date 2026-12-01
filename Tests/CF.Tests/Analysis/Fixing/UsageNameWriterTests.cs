using System.Collections.Generic;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NameRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of the name a usage is written with, fixed through the whole run.
/// </summary>
public sealed class UsageNameWriterTests
{
    private static string[] Header { get; } = new string[] { "using System;", "using System.Collections.Generic;", string.Empty, "class A", "{", "    void M(string s)", "    {" };

    private static string[] Footer { get; } = new string[] { "    }", "}" };

    private static string InM(params string[] body)
    {
        var lines = new List<string>(Header);

        lines.AddRange(body);
        lines.AddRange(Footer);

        return Lines(lines.ToArray());
    }

    /// <summary>
    /// Every place that writes the .NET name of a type is written with the keyword, the qualification included, and the one
    /// inside nameof is left alone, because the text the program gets would change.
    /// </summary>
    [Fact]
    public void EveryPlaceIsWrittenWithTheKeywordAndTheOneInsideNameofIsLeftAlone()
    {
        var text = InM("        Int32 a = Int32.Parse(s);", "        System.Int32 b;", "        List<Int32> c;", "        var t = typeof(String);", "        var o = new Object();", "        var n = nameof(Int32);", "        global::System.String g;");
        var expected = InM("        int a = int.Parse(s);", "        int b;", "        List<int> c;", "        var t = typeof(string);", "        var o = new object();", "        var n = nameof(Int32);", "        string g;");

        var fixedCode = Fix(text, ForbidNetNames("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 8, 8, 9, 10, 11, 12, 14 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(13, fixedCode.NotFixed[0].Line);
        Assert.Equal(24, fixedCode.NotFixed[0].Column);
        Assert.Equal("the name is inside nameof", fixedCode.NotFixed[0].Reason);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A file that declares a type of its own named Int32 does not use the system type there: the place is not reported, and
    /// only the place that names the system type is written.
    /// </summary>
    [Fact]
    public void ATypeOfTheFileNamedInt32IsNotReportedAndNotTouched()
    {
        var text = Lines("class Int32", "{", "}", "class A", "{", "    Int32 own;", "    System.Int32 system;", "}");
        var expected = Lines("class Int32", "{", "}", "class A", "{", "    Int32 own;", "    int system;", "}");

        var fixedCode = Fix(text, ForbidNetNames("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 7 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A rule that asks the .NET name gets it where the name alone means the type: with the using directive.
    /// </summary>
    [Fact]
    public void ARuleThatAsksTheNetNameGetsItWhereAUsingDirectiveIsThere()
    {
        var text = Lines("using System;", "", "class A", "{", "    void M()", "    {", "        int a = 1;", "    }", "}");
        var expected = Lines("using System;", "", "class A", "{", "    void M()", "    {", "        Int32 a = 1;", "    }", "}");

        var fixedCode = Fix(text, AskNetNameOfInt32("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 7 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// Without the using directive the .NET name alone does not resolve, so the keyword stays, with the reason.
    /// </summary>
    [Fact]
    public void WithoutTheUsingDirectiveTheKeywordStaysWithTheReason()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "        int a = 1;", "    }", "}");

        var fixedCode = Fix(text, AskNetNameOfInt32("T-A"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(5, fixedCode.NotFixed[0].Line);
        Assert.Equal(9, fixedCode.NotFixed[0].Column);
        Assert.Equal("`Int32` alone does not resolve here", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A rule that forbids the keyword is met by the .NET name, except where that name alone would mean another type: an alias
    /// of the file called Int32 stands for something else, and the keyword stays.
    /// </summary>
    [Fact]
    public void ANetNameThatWouldMeanAnotherTypeLeavesTheKeyword()
    {
        var text = Lines("using System;", "using Int32 = System.String;", "", "class A", "{", "    int a;", "}");

        var fixedCode = Fix(text, ForbidKeywords("T-A"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`Int32` alone would mean another type here", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A place that is written with an alias of the type is left alone, with the reason.
    /// </summary>
    [Fact]
    public void ANameThatIsAnAliasIsLeftAlone()
    {
        var text = Lines("using System;", "using Int32 = System.Int32;", "", "class A", "{", "    Int32 a;", "}");

        var fixedCode = Fix(text, ForbidNetNames("T-A"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the name is an alias", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A file with carriage returns and tabs keeps every other byte.
    /// </summary>
    [Fact]
    public void AFileWithCarriageReturnsAndTabsKeepsEveryOtherByte()
    {
        var text = WithCrLf(WithTabs(InM("        Int32 a = Int32.Parse(s);", "        System.String b;")));
        var expected = WithCrLf(WithTabs(InM("        int a = int.Parse(s);", "        string b;")));

        var fixedCode = Fix(text, ForbidNetNames("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }
}