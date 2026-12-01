using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins how the writer behaves between files and in depth: starting again, the indent size, nesting and the line ending.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class BufferBehaviorTests
{
    /// <summary>
    /// Two writings one after the other give two independent texts: starting again clears the text and the indentation.
    /// </summary>
    [Fact]
    public void TwoWritingsOneAfterTheOtherGiveTwoIndependentTexts()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass("public", "First");
        CSharpFile.Line("one()");

        var first = CSharpFile.ToString();

        CSharpFile.Start(4);
        CSharpFile.Line("two()");

        var second = CSharpFile.ToString();

        Assert.Equal(ExpectedText.Lines("public class First", "{", "    one();"), first);
        Assert.Equal(ExpectedText.Lines("two();"), second);
    }

    /// <summary>
    /// A new file starts empty and a text already taken is not changed by what is written after it.
    /// </summary>
    [Fact]
    public void ATextAlreadyTakenIsNotChangedByWhatIsWrittenAfterIt()
    {
        CSharpFile.Start(4);
        CSharpFile.Line("kept()");

        var kept = CSharpFile.ToString();

        CSharpFile.Line("added()");

        Assert.Equal(ExpectedText.Lines("kept();"), kept);
        Assert.Equal(ExpectedText.Lines("kept();", "added();"), CSharpFile.ToString());

        CSharpFile.Start(4);

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// The indent size given to Start is kept by the files that start without one.
    /// </summary>
    [Fact]
    public void TheIndentSizeGivenToStartIsKeptByTheFilesThatStartWithoutOne()
    {
        CSharpFile.Start(2);
        CSharpFile.OpenBlock();
        CSharpFile.OpenBlock();
        CSharpFile.Line("deep()");
        CSharpFile.CloseBlock();
        CSharpFile.CloseBlock();

        var withTwo = CSharpFile.ToString();

        CSharpFile.Start();
        CSharpFile.OpenBlock();
        CSharpFile.Line("kept()");
        CSharpFile.CloseBlock();

        var kept = CSharpFile.ToString();

        CSharpFile.Start(3);
        CSharpFile.LineIndented("step()");

        var withThree = CSharpFile.ToString();

        CSharpFile.Start(4);

        Assert.Equal(ExpectedText.Lines("{", "  {", "    deep();", "  }", "}"), withTwo);
        Assert.Equal(ExpectedText.Lines("{", "  kept();", "}"), kept);
        Assert.Equal(ExpectedText.Lines("   step();"), withThree);
    }

    /// <summary>
    /// Two levels of indentation deep: a class, a method and a statement under an if, each four spaces deeper.
    /// </summary>
    [Fact]
    public void TwoLevelsDeepEveryLineIsFourSpacesDeeperThanTheOneBefore()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass("public", "Outer");
        CSharpFile.OpenMethod("public", "void", "Run", string.Empty);
        CSharpFile.If("ready");
        CSharpFile.OpenBlock();
        CSharpFile.Line("go()");
        CSharpFile.CloseBlock();
        CSharpFile.CloseBlock();
        CSharpFile.CloseType();

        var expected = ExpectedText.Lines(
            "public class Outer",
            "{",
            "    public void Run()",
            "    {",
            "        if(ready)",
            "        {",
            "            go();",
            "        }",
            "    }",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Indenting and outdenting by hand never goes past the left margin, and a block closed there writes its brace at the
    /// margin.
    /// </summary>
    [Fact]
    public void OutdentingNeverGoesPastTheLeftMargin()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Line("one()");
        CSharpFile.Indent();
        CSharpFile.Line("two()");
        CSharpFile.Outdent();
        CSharpFile.Outdent();
        CSharpFile.Outdent();
        CSharpFile.Line("zero()");
        CSharpFile.CloseBlock();
        CSharpFile.Line("still()");

        var expected = ExpectedText.Lines("    one();", "        two();", "zero();", "}", "still();");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The writer ends every line with a carriage return and a line feed, never a line feed alone.
    /// </summary>
    [Fact]
    public void EveryLineEndsWithACarriageReturnAndALineFeed()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass("public", "Ends");
        CSharpFile.Line("a()");
        CSharpFile.EmptyLine();
        CSharpFile.Comment("note");
        CSharpFile.CloseType();

        var text = CSharpFile.ToString();
        var lineFeeds = 0;
        var carriageReturns = 0;

        for(var i = 0; i < text.Length; i++)
        {
            if(text[i] == '\n')
            {
                lineFeeds++;
                Assert.Equal('\r', text[i - 1]);
            }

            if(text[i] == '\r')
            {
                carriageReturns++;
                Assert.Equal('\n', text[i + 1]);
            }
        }

        Assert.Equal(6, lineFeeds);
        Assert.Equal(6, carriageReturns);
        Assert.Equal("\r\n", ExpectedText.NewLine);
    }
}