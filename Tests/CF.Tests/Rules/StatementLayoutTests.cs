using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Reader;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks the syntax facts used by layout rules.</summary>
public sealed class StatementLayoutTests
{
    /// <summary>Checks that the compiler's line breaks determine the file's line-ending category.</summary>
    /// <param name="source">Source with or without line terminators.</param>
    /// <param name="expected">The line-ending category.</param>
    [Theory]
    [InlineData("", "none")]
    [InlineData("class C {}", "none")]
    [InlineData("class C {}\n", "lf")]
    [InlineData("class C {}\r\n", "crlf")]
    [InlineData("class C {}\r", "cr")]
    [InlineData("class C {}\n\r\n", "mixed")]
    [InlineData("class C {}\n\r", "mixed")]
    [InlineData("class C {}\u0085", "other")]
    [InlineData("class C {}\u2028", "other")]
    [InlineData("class C {}\u2029", "other")]
    [InlineData("class C {}\r\n\n\u2028", "other")]
    public void ReadsFileLineEndings(string source, string expected)
    {
        var file = Assert.Single(Read(source, "file"));

        Assert.Equal(expected, Text(file, "lineEndings"));
    }

    /// <summary>Checks statement kind names, including the variants that share a name.</summary>
    /// <param name="statement">A statement directly inside a block.</param>
    /// <param name="kind">The rule vocabulary for the statement kind.</param>
    [Theory]
    [InlineData("var x = 0;", "declaration")]
    [InlineData("using var x = Open();", "declaration")]
    [InlineData("Work();", "expression")]
    [InlineData("if(x) Work();", "if")]
    [InlineData("return;", "return")]
    [InlineData("throw;", "throw")]
    [InlineData("break;", "break")]
    [InlineData("continue;", "continue")]
    [InlineData("for(;;) Work();", "for")]
    [InlineData("foreach(var x in items) Work();", "foreach")]
    [InlineData("foreach(var (x, y) in items) Work();", "foreach")]
    [InlineData("while(x) Work();", "while")]
    [InlineData("do Work(); while(x);", "do")]
    [InlineData("switch(x) {}", "switch")]
    [InlineData("try {} finally {}", "try")]
    [InlineData("using(Open()) Work();", "using")]
    [InlineData("lock(x) Work();", "lock")]
    [InlineData("{}", "block")]
    [InlineData("yield return x;", "yield")]
    [InlineData("yield break;", "yield")]
    [InlineData("goto target;", "goto")]
    [InlineData("goto case 0;", "goto")]
    [InlineData("goto default;", "goto")]
    [InlineData("void Local() {}", "local-function")]
    [InlineData(";", "empty")]
    [InlineData("checked {}", "checked")]
    [InlineData("unchecked {}", "checked")]
    [InlineData("fixed(int* p = x) {}", "fixed")]
    [InlineData("unsafe {}", "unsafe")]
    [InlineData("target: Work();", "labeled")]
    public void ReadsTheKindOfEachDirectStatement(string statement, string kind)
    {
        var artifact = Assert.Single(Statements(statement));

        Assert.Equal(kind, Text(artifact, "kind"));
        Assert.Equal(1, Value(artifact, "lines").Number);
        Assert.Equal("none", Text(artifact, "follows"));
    }

    /// <summary>Checks the last switch label as the first statement's anchor and visits nested blocks.</summary>
    [Fact]
    public void ReadsSwitchSectionsAndNestedBlocks()
    {
        var statements = Statements(
            "switch(x)\n{\ncase 1:\n\ncase 2:\nWork();\n{\n\nNested();\n}\nbreak;\ndefault:\n\nreturn;\n}");

        Assert.Equal(6, statements.Count);
        Assert.Equal("switch", Text(statements[0], "kind"));
        Assert.Equal(15, Value(statements[0], "lines").Number);
        Assert.Equal("none", Text(statements[1], "follows"));
        Assert.False(Value(statements[1], "blankLineBefore").Flag);
        Assert.Equal(statements[1].Span.StartLine - 1, Assert.Single(statements[1].Reach.DependsOn).StartLine);
        Assert.Equal("block", Text(statements[2], "kind"));
        Assert.Equal("break", Text(statements[3], "kind"));
        Assert.Equal("none", Text(statements[4], "follows"));
        Assert.True(Value(statements[4], "blankLineBefore").Flag);
        Assert.Equal("none", Text(statements[5], "follows"));
        Assert.True(Value(statements[5], "blankLineBefore").Flag);
    }

    /// <summary>Checks which trivia can separate two statements with a blank line.</summary>
    /// <param name="between">Text immediately after the previous statement's semicolon.</param>
    /// <param name="expected">Whether a whitespace-only line falls outside comments and directives.</param>
    [Theory]
    [InlineData(" ", false)]
    [InlineData("\n", false)]
    [InlineData("\n \t\n", true)]
    [InlineData("\r\n\r\n", true)]
    [InlineData("\u2028\u2028", true)]
    [InlineData("\n\n// Next.\n", true)]
    [InlineData("\n// Next.\n", false)]
    [InlineData("\n/* With\n\nan empty line. */\n", false)]
    [InlineData("\n/* With\n\nan empty line. */\n\n", true)]
    [InlineData("\n#region Layout\n#endregion\n", false)]
    [InlineData("\n\n#region Layout\n#endregion\n", true)]
    [InlineData("\n#if OMITTED\n\n#endif\n", false)]
    public void CountsOnlyBlankLinesInLeadingTrivia(string between, bool expected)
    {
        var statements = Statements($"Work();{between}Next();");

        Assert.Equal(expected, Value(statements[1], "blankLineBefore").Flag);
    }

    /// <summary>Checks that a multiline literal contributes to statement length alone.</summary>
    [Fact]
    public void LinesInsideStringLiteralsDoNotSeparateStatements()
    {
        var statements = Statements("var text = @\"first\n\nlast\";\nNext();");

        Assert.Equal(3, Value(statements[0], "lines").Number);
        Assert.False(Value(statements[1], "blankLineBefore").Flag);
    }

    /// <summary>Checks all forms of the predecessor category for an if statement.</summary>
    /// <param name="statement">The preceding if statement.</param>
    /// <param name="expected">How the preceding statement is classified.</param>
    [Theory]
    [InlineData("if(x) return;", "early-exit")]
    [InlineData("if(x) { continue; }", "early-exit")]
    [InlineData("if(x) break;", "early-exit")]
    [InlineData("if(x) { throw new Exception(); }", "early-exit")]
    [InlineData("if(x) { Log(); return; }", "other")]
    [InlineData("if(x) return; else Work();", "other")]
    [InlineData("if(x) yield break;", "other")]
    public void RecognizesOnlyAnIfWithASingleExitAndNoElse(string statement, string expected)
    {
        var statements = Statements($"{statement}\nNext();");

        Assert.Equal(expected, Text(statements[1], "follows"));
    }

    /// <summary>Checks that declarations later in a block have a separate category.</summary>
    [Fact]
    public void DistinguishesOpeningAndLaterDeclarations()
    {
        var statements = Statements("var x = One();\nvar y = Two();\nWork(x);\nvar z = Three();\nWork(y, z);");

        Assert.Equal("none", Text(statements[0], "follows"));
        Assert.Equal("opening-declaration", Text(statements[1], "follows"));
        Assert.Equal("opening-declaration", Text(statements[2], "follows"));
        Assert.Equal("other", Text(statements[3], "follows"));
        Assert.Equal("declaration", Text(statements[4], "follows"));
    }

    /// <summary>Checks that the guard matches a read of a name from the previous declaration.</summary>
    /// <param name="condition">The condition of the if statement.</param>
    /// <param name="expected">Whether it reads a variable declared previously.</param>
    [Theory]
    [InlineData("x == null", true)]
    [InlineData("y == null", true)]
    [InlineData("@x == null", true)]
    [InlineData("x.Ready", true)]
    [InlineData("nameof(x) == name", true)]
    [InlineData("other.x == null", false)]
    [InlineData("other?.x == null", false)]
    [InlineData("Check(x: 1)", false)]
    [InlineData("Check(x: y)", true)]
    [InlineData("(x = null) == null", false)]
    [InlineData("Get(out x)", false)]
    [InlineData("z == null", false)]
    public void DetectsBareIdentifierReadsOfThePreviousLocal(string condition, bool expected)
    {
        var statements = Statements($"object x = Read(), y = Read();\nif({condition}) return;");

        Assert.Equal(expected, Value(statements[1], "guardsPrevious").Flag);
        Assert.False(Value(statements[0], "guardsPrevious").Flag);
    }

    /// <summary>Checks which declarations outside a local declaration statement are visible to a guard.</summary>
    /// <param name="previous">The statement before the guard.</param>
    /// <param name="name">The local read in the guard.</param>
    /// <param name="expected">Whether the previous statement introduced the local.</param>
    [Theory]
    [InlineData("var (x, (y, _)) = Read();", "y", true)]
    [InlineData("(int x, int y) = Read();", "x", true)]
    [InlineData("int.TryParse(s, out var n);", "n", true)]
    [InlineData("int.TryParse(s, out int n);", "n", true)]
    [InlineData("var ok = int.TryParse(s, out var n);", "n", true)]
    [InlineData("if(int.TryParse(s, out var n)) Work();", "n", true)]
    [InlineData("int.TryParse(s, out n);", "n", false)]
    [InlineData("if(o is not string s) return;", "s", false)]
    [InlineData("if(ready) { int.TryParse(s, out var n); }", "n", false)]
    [InlineData("Run(() => int.TryParse(s, out var n));", "n", false)]
    public void DetectsDeconstructionAndOutLocals(string previous, string name, bool expected)
    {
        var statements = Statements($"{previous}\nif({name} == default) return;");

        Assert.Equal(expected, Value(statements[1], "guardsPrevious").Flag);
    }

    /// <summary>Checks that a first assertion in a block never demands a leading blank line.</summary>
    [Fact]
    public void FirstStatementInFactConsumesTheFirstAssert()
    {
        var single = Assert.Single(Statements("Assert.Empty(x);", "[Fact]"));
        var repeated = Statements("Assert.Empty(x);\nAssert.Empty(y);", "[Fact]");
        var declaration = Statements("var p = Assert.Single(a);\nAssert.Equal(1, p);", "[Fact]");

        Assert.False(Value(single, "firstAssert").Flag);
        Assert.False(Value(repeated[0], "firstAssert").Flag);
        Assert.False(Value(repeated[1], "firstAssert").Flag);
        Assert.False(Value(declaration[0], "firstAssert").Flag);
        Assert.False(Value(declaration[1], "firstAssert").Flag);
    }

    /// <summary>Checks assertions inside declarations and the accepted test attribute spellings.</summary>
    /// <param name="attribute">The attribute written above the method.</param>
    /// <param name="expected">Whether the method is recognized as an xUnit test.</param>
    [Theory]
    [InlineData("[Fact]", true)]
    [InlineData("[Xunit.FactAttribute]", true)]
    [InlineData("[Theory]", true)]
    [InlineData("[global::Xunit.TheoryAttribute]", true)]
    [InlineData("[Other]", false)]
    [InlineData("", false)]
    public void TheFirstAssertCanBeInsideADeclaration(string attribute, bool expected)
    {
        var statements = Statements("var a = Read();\nvar p = Assert.Single(a);\nAssert.Equal(1, p);", attribute);

        Assert.False(Value(statements[0], "firstAssert").Flag);
        Assert.Equal("declaration", Text(statements[1], "kind"));
        Assert.Equal(expected, Value(statements[1], "firstAssert").Flag);
        Assert.False(Value(statements[2], "firstAssert").Flag);
    }

    /// <summary>Checks that an assertion in a nested block is attributed to the containing statement.</summary>
    [Fact]
    public void FindsAnAssertInAControlFlowStatement()
    {
        var statements = Statements("Setup();\nif(ready) { Assert.Empty(a); }\nAssert.Empty(b);", "[Fact]");

        Assert.True(Value(statements[1], "firstAssert").Flag);
        Assert.False(Value(statements[2], "firstAssert").Flag);
        Assert.False(Value(statements[3], "firstAssert").Flag);
    }

    /// <summary>Checks that walking to find an assert skips callable bodies inside a test.</summary>
    [Fact]
    public void IgnoresAssertionsInsideLambdasAndLocalFunctions()
    {
        var statements = Statements(
            "Setup();\nUse(() => { Assert.Empty(a); });\nvoid Local() { Assert.Empty(b); }\nAssert.Empty(c);", "[Fact]");

        Assert.Equal(6, statements.Count);

        for(var i = 0; i < statements.Count; i++)
        {
            Assert.Equal(i == 3, Value(statements[i], "firstAssert").Flag);
        }
    }

    private static List<Artifact> Statements(string body, string attribute = "")
    {
        return Read($"class C {{\n{attribute}\nvoid Run()\n{{\n{body}\n}}\n}}", "statement");
    }

    private static List<Artifact> Read(string source, string type)
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/C.cs", "csharp", source));
        var matches = new List<Artifact>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, type) == 0)
                matches.Add(artifact);
        }

        return matches;
    }

    private static string Text(Artifact artifact, string property)
    {
        return Value(artifact, property).Text;
    }

    private static PropertyValue Value(Artifact artifact, string property)
    {
        return Assert.IsType<Property>(artifact.FindProperty(property)).Value;
    }
}