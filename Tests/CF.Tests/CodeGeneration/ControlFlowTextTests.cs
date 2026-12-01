using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for if, while, do and switch (ControlFlow.cs): each writes only its own line.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class ControlFlowTextTests
{
    /// <summary>
    /// If, else if and else each write their line and the block is opened by the caller, without a space after the keyword.
    /// </summary>
    [Fact]
    public void IfElseIfAndElseWriteOnlyTheirOwnLine()
    {
        CSharpFile.Start(4);
        CSharpFile.If("left > right");
        CSharpFile.OpenBlock();
        CSharpFile.Line("one()");
        CSharpFile.CloseBlock();
        CSharpFile.ElseIf("left == middle");
        CSharpFile.OpenBlock();
        CSharpFile.Line("two()");
        CSharpFile.CloseBlock();
        CSharpFile.Else();
        CSharpFile.OpenBlock();
        CSharpFile.Line("three()");
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "if(left > right)",
            "{",
            "    one();",
            "}",
            "else if(left == middle)",
            "{",
            "    two();",
            "}",
            "else",
            "{",
            "    three();",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A statement under an if without braces is written one level deeper with LineIndented.
    /// </summary>
    [Fact]
    public void AStatementUnderAnIfWithoutBracesIsOneLevelDeeper()
    {
        CSharpFile.Start(4);
        CSharpFile.If("ready");
        CSharpFile.LineIndented("start()");

        Assert.Equal(ExpectedText.Lines("if(ready)", "    start();"), CSharpFile.ToString());
    }

    /// <summary>
    /// While, do and the closing while of a do loop write their lines; the closing one ends in a semicolon.
    /// </summary>
    [Fact]
    public void WhileAndDoWriteTheirLines()
    {
        CSharpFile.Start(4);
        CSharpFile.While("running");
        CSharpFile.OpenBlock();
        CSharpFile.Line("tick()");
        CSharpFile.CloseBlock();
        CSharpFile.Do();
        CSharpFile.OpenBlock();
        CSharpFile.Line("retry()");
        CSharpFile.CloseBlock();
        CSharpFile.DoWhile("failed");

        var expected = ExpectedText.Lines(
            "while(running)",
            "{",
            "    tick();",
            "}",
            "do",
            "{",
            "    retry();",
            "}",
            "while(failed);");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Switch, case, default and break write their lines; the statements under a case are indented by hand.
    /// </summary>
    [Fact]
    public void SwitchCaseDefaultAndBreakWriteTheirLines()
    {
        CSharpFile.Start(4);
        CSharpFile.Switch("kind");
        CSharpFile.OpenBlock();
        CSharpFile.Case("Kind.Red");
        CSharpFile.Indent();
        CSharpFile.Line("paintRed()");
        CSharpFile.Break();
        CSharpFile.Outdent();
        CSharpFile.CaseDefault();
        CSharpFile.Indent();
        CSharpFile.Line("paintGrey()");
        CSharpFile.Break();
        CSharpFile.Outdent();
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "switch(kind)",
            "{",
            "    case Kind.Red:",
            "        paintRed();",
            "        break;",
            "    default:",
            "        paintGrey();",
            "        break;",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}