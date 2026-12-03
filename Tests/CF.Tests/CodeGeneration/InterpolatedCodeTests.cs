using System;
using System.Globalization;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for arguments written as interpolated strings (InterpolatedCode.cs), one test for each
/// distinct shape of overload: a statement with the semicolon rule, a statement with a comment, a line with no ending, a
/// statement after a keyword, a line between an opening and a closing text, a condition, loose text and a comment, and
/// the way the values are formatted.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class InterpolatedCodeTests
{
    /// <summary>
    /// A line from an interpolated string follows the semicolon rule of the string overload.
    /// </summary>
    [Fact]
    public void ALineFromAnInterpolatedStringFollowsTheSemicolonRule()
    {
        var name = "total";
        var value = 42;
        var ended = "call(x);";
        var listed = "first,";
        var empty = string.Empty;

        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Line($"var {name} = {value}");
        CSharpFile.Line($"{ended}");
        CSharpFile.Line($"{listed}");
        CSharpFile.Line($"{empty}");

        var expected = ExpectedText.Lines(
            "    var total = 42;",
            "    call(x);",
            "    first,",
            "    ;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>Generated numeric literals use a decimal point and ASCII minus under a different culture.</summary>
    [Fact]
    public void NumericLiteralsUseInvariantFormatting()
    {
        var previousCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");

            CSharpFile.Start(4);
            CSharpFile.Line($"var rate = {1.5}");
            CSharpFile.Line($"var delta = {-5}");

            Assert.Equal(ExpectedText.Lines("var rate = 1.5;", "var delta = -5;"), CSharpFile.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    /// <summary>
    /// A line with a comment from an interpolated string writes the comment after the statement.
    /// </summary>
    [Fact]
    public void ALineWithACommentFromAnInterpolatedStringWritesTheCommentAfterTheStatement()
    {
        var amount = 5;
        var kind = "retries";

        CSharpFile.Start(4);
        CSharpFile.Line($"limit = {amount}", $"set {kind}");

        Assert.Equal(ExpectedText.Lines("limit = 5; // set retries"), CSharpFile.ToString());
    }

    /// <summary>
    /// An indented line and a line with no ending from interpolated strings write the text as the string overloads do.
    /// </summary>
    [Fact]
    public void AnIndentedLineAndALineWithNoEndingFromInterpolatedStringsWriteLikeTheStringOverloads()
    {
        var step = 3;
        var label = "retry";

        CSharpFile.Start(4);
        CSharpFile.LineIndented($"step = {step}");
        CSharpFile.LineNoEnding($"{label}: // kept");

        var expected = ExpectedText.Lines("    step = 3;", "retry: // kept");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A return from an interpolated string writes the keyword, the text and the semicolon rule; without an ending it writes
    /// no semicolon, and indented it is one level deeper.
    /// </summary>
    [Fact]
    public void AReturnFromAnInterpolatedStringWritesTheKeywordAndTheText()
    {
        var left = "first";
        var right = 9;
        var open = "head +";
        var inner = "last";

        CSharpFile.Start(4);
        CSharpFile.Return($"{left} * {right}");
        CSharpFile.ReturnNoEnding($"{open}");
        CSharpFile.ReturnIndented($"{inner}");

        var expected = ExpectedText.Lines("return first * 9;", "return head +", "    return last;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Statements that start with a keyword write the keyword, the formatted text and the semicolon rule.
    /// </summary>
    [Fact]
    public void StatementsAfterAKeywordWriteTheKeywordAndTheFormattedText()
    {
        var one = "new Failure(1)";
        var two = "item";
        var three = "var s = Open()";
        var four = "var t = OpenAsync()";
        var five = "7";
        var six = "finish";

        CSharpFile.Start(4);
        CSharpFile.Throw($"{one}");
        CSharpFile.YieldReturn($"{two}");
        CSharpFile.UsingDeclaration($"{three}");
        CSharpFile.AwaitUsingDeclaration($"{four}");
        CSharpFile.GotoCase($"{five}");
        CSharpFile.Goto($"{six};");

        var expected = ExpectedText.Lines(
            "throw new Failure(1);",
            "yield return item;",
            "using var s = Open();",
            "await using var t = OpenAsync();",
            "goto case 7;",
            "goto finish;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Lines with the formatted text between an opening and a closing text write no semicolon.
    /// </summary>
    [Fact]
    public void LinesBetweenAnOpeningAndAClosingTextWriteNoSemicolon()
    {
        var a = "var s = Open()";
        var b = "var t = OpenAsync()";
        var c = "gate";
        var d = "Exception ex";
        var e = "byte* p = buffer";
        var f = "done";

        CSharpFile.Start(4);
        CSharpFile.Using($"{a}");
        CSharpFile.AwaitUsing($"{b}");
        CSharpFile.Lock($"{c}");
        CSharpFile.Catch($"{d}");
        CSharpFile.Fixed($"{e}");
        CSharpFile.Label($"{f}");

        var expected = ExpectedText.Lines(
            "using(var s = Open())",
            "await using(var t = OpenAsync())",
            "lock(gate)",
            "catch(Exception ex)",
            "fixed(byte* p = buffer)",
            "done:");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Conditions and cases from interpolated strings write their keyword, the text and the closing.
    /// </summary>
    [Fact]
    public void ConditionsAndCasesFromInterpolatedStringsWriteTheirKeywordAndClosing()
    {
        var a = 1;
        var b = 2;
        var c = "ready";
        var d = "mode";
        var e = "Kind.Red";

        CSharpFile.Start(4);
        CSharpFile.If($"{a} < {b}");
        CSharpFile.ElseIf($"{b} < {a}");
        CSharpFile.While($"{c}");
        CSharpFile.Switch($"{d}");
        CSharpFile.Case($"{e}");

        var expected = ExpectedText.Lines("if(1 < 2)", "else if(2 < 1)", "while(ready)", "switch(mode)", "case Kind.Red:");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Loose text and a comment from interpolated strings write the text where the file is, or after the indentation.
    /// </summary>
    [Fact]
    public void LooseTextAndACommentFromInterpolatedStringsWriteWhereTheFileIs()
    {
        var head = "alpha";
        var tail = 8;
        var indented = "beta";
        var note = "gamma";

        CSharpFile.Start(4);
        CSharpFile.Append($"{head}-{tail}");
        CSharpFile.CloseLine();
        CSharpFile.Indent();
        CSharpFile.AppendIndented($"{indented}");
        CSharpFile.CloseLine();
        CSharpFile.Comment($"about {note}");

        var expected = ExpectedText.Lines("alpha-8;", "    beta;", "    // about gamma");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The values are formatted as a string would be: aligned, with a format, from a span, from an object, from a generic
    /// value, and null as nothing.
    /// </summary>
    [Fact]
    public void TheValuesAreFormattedAsAStringWouldBe()
    {
        var name = "ab";
        var number = 42;
        var nothing = (string)null;
        var boxed = (object)7L;
        var span = "xyzw".AsSpan(1, 2);
        var kind = AccessModifiers.Internal;
        var flag = true;
        var character = 'q';

        CSharpFile.Start(4);
        CSharpFile.LineNoEnding($"[{name,6}] [{name,-6}] [{number,5}] [{number:D4}] [{number,6:X}]");
        CSharpFile.LineNoEnding($"[{nothing}] [{boxed}] [{boxed,4}] [{boxed:D3}] [{span}] [{span,5}]");
        CSharpFile.LineNoEnding($"[{kind}] [{flag}] [{character}] [{character,3}]");

        var expected = ExpectedText.Lines(
            "[    ab] [ab    ] [   42] [0042] [    2A]",
            "[] [7] [   7] [007] [yz] [   yz]",
            "[Internal] [True] [q] [  q]");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An interpolated string whose own value writes another interpolated line is refused; starting a new file clears what
    /// the failed file left behind.
    /// </summary>
    [Fact]
    public void AnInterpolatedArgumentInsideAnotherIsRefusedAndAStartClearsIt()
    {
        var refused = (InvalidOperationException)null;

        CSharpFile.Start(4);

        try
        {
            CSharpFile.Line($"outer {Inner()}");
        }
        catch(InvalidOperationException ex)
        {
            refused = ex;
        }

        Assert.NotNull(refused);
        Assert.Equal("An interpolated argument of CSharpFile is used inside another one.", refused.Message);

        CSharpFile.Start(4);
        CSharpFile.Line($"fresh {7}");

        Assert.Equal(ExpectedText.Lines("fresh 7;"), CSharpFile.ToString());
    }

    private static string Inner()
    {
        CSharpFile.Line($"inner {1}");

        return "unreached";
    }
}