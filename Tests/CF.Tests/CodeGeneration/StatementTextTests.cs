using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for statements (Statements.cs).
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class StatementTextTests
{
    /// <summary>
    /// Return, continue and their indented forms write their keyword, the expression and the semicolon rule.
    /// </summary>
    [Fact]
    public void ReturnAndContinueWriteTheirKeywordsAndTheSemicolonRule()
    {
        CSharpFile.Start(4);
        CSharpFile.Return("total");
        CSharpFile.Return("done;");
        CSharpFile.Return();
        CSharpFile.ReturnNoEnding("first +");
        CSharpFile.ReturnIndented("inner");
        CSharpFile.ReturnIndented();
        CSharpFile.Continue();
        CSharpFile.ContinueIndented();

        var expected = ExpectedText.Lines(
            "return total;",
            "return done;",
            "return;",
            "return first +",
            "    return inner;",
            "    return;",
            "continue;",
            "    continue;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A for writes its three parts, leaving out the empty ones but keeping their semicolons.
    /// </summary>
    [Fact]
    public void AForWritesItsThreePartsAndKeepsTheSemicolonsOfTheEmptyOnes()
    {
        CSharpFile.Start(4);
        CSharpFile.For("var i = 0", "i < size", "i++");
        CSharpFile.For(string.Empty, string.Empty, string.Empty);
        CSharpFile.For("var j = 1", string.Empty, "j *= 2");
        CSharpFile.For("k = 5", "k > 0", string.Empty);

        var expected = ExpectedText.Lines(
            "for(var i = 0; i < size; i++)",
            "for(;;)",
            "for(var j = 1;; j *= 2)",
            "for(k = 5; k > 0;)");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A foreach writes var when no type is given, and the type when one is; so does an await foreach.
    /// </summary>
    [Fact]
    public void ForeachWritesVarWhenNoTypeIsGivenAndTheTypeWhenOneIs()
    {
        CSharpFile.Start(4);
        CSharpFile.ForEach("item", "items");
        CSharpFile.ForEach("string", "name", "names");
        CSharpFile.AwaitForEach("entry", "stream");
        CSharpFile.AwaitForEach("Row", "row", "rows");

        var expected = ExpectedText.Lines(
            "foreach(var item in items)",
            "foreach(string name in names)",
            "await foreach(var entry in stream)",
            "await foreach(Row row in rows)");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Try, the four forms of catch, finally, throw and rethrow write their lines.
    /// </summary>
    [Fact]
    public void ExceptionHandlingStatementsWriteTheirLines()
    {
        CSharpFile.Start(4);
        CSharpFile.Try();
        CSharpFile.Catch();
        CSharpFile.Catch("IOException");
        CSharpFile.Catch("Exception ex", "ex.HResult == 5");
        CSharpFile.Finally();
        CSharpFile.Throw("new Failure()");
        CSharpFile.Throw("again;");
        CSharpFile.Rethrow();

        var expected = ExpectedText.Lines(
            "try",
            "catch",
            "catch(IOException)",
            "catch(Exception ex) when(ex.HResult == 5)",
            "finally",
            "throw new Failure();",
            "throw again;",
            "throw;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Using, await using, their declarations and lock write their lines.
    /// </summary>
    [Fact]
    public void ResourceAndLockStatementsWriteTheirLines()
    {
        CSharpFile.Start(4);
        CSharpFile.Using("var stream = Open()");
        CSharpFile.UsingDeclaration("var reader = Read()");
        CSharpFile.AwaitUsing("var pipe = OpenAsync()");
        CSharpFile.AwaitUsingDeclaration("var source = ReadAsync()");
        CSharpFile.Lock("gate");

        var expected = ExpectedText.Lines(
            "using(var stream = Open())",
            "using var reader = Read();",
            "await using(var pipe = OpenAsync())",
            "await using var source = ReadAsync();",
            "lock(gate)");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The iterator statements, the case with a guard and the jumps write their lines.
    /// </summary>
    [Fact]
    public void IteratorGuardAndJumpStatementsWriteTheirLines()
    {
        CSharpFile.Start(4);
        CSharpFile.YieldReturn("next");
        CSharpFile.YieldBreak();
        CSharpFile.CaseWhen("int n", "n > 3");
        CSharpFile.GotoCase("4");
        CSharpFile.GotoDefault();
        CSharpFile.Goto("finish");
        CSharpFile.Label("finish");

        var expected = ExpectedText.Lines(
            "yield return next;",
            "yield break;",
            "case int n when n > 3:",
            "goto case 4;",
            "goto default;",
            "goto finish;",
            "finish:");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Checked, unchecked, unsafe and fixed write their lines.
    /// </summary>
    [Fact]
    public void CheckedUncheckedUnsafeAndFixedWriteTheirLines()
    {
        CSharpFile.Start(4);
        CSharpFile.Checked();
        CSharpFile.Unchecked();
        CSharpFile.Unsafe();
        CSharpFile.Fixed("byte* start = buffer");

        var expected = ExpectedText.Lines("checked", "unchecked", "unsafe", "fixed(byte* start = buffer)");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}