using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for type declarations (Types.cs). Every method here that takes more than four parameters is
/// called with a different text in every position.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class TypeTextTests
{
    /// <summary>
    /// A class writes its modifiers, its name, its base list after a colon and its constraints on their own line, then a block.
    /// </summary>
    [Fact]
    public void AClassWritesItsBaseListAndItsConstraintsOnTheirOwnLine()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass("public sealed partial", "Repository<TItem>", "BaseRepo, IDisposable", "where TItem : class");
        CSharpFile.CloseType();

        var expected = ExpectedText.Lines(
            "public sealed partial class Repository<TItem> : BaseRepo, IDisposable",
            "    where TItem : class",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Null or empty modifiers, base list and constraints write nothing.
    /// </summary>
    [Fact]
    public void NullOrEmptyModifiersBaseListAndConstraintsWriteNothing()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass(null, "Plain");
        CSharpFile.CloseType();
        CSharpFile.OpenClass(string.Empty, "Blank", string.Empty, string.Empty);
        CSharpFile.CloseType();

        var expected = ExpectedText.Lines("class Plain", "{", "}", "class Blank", "{", "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A struct and an interface write their keywords, base lists and constraints.
    /// </summary>
    [Fact]
    public void AStructAndAnInterfaceWriteTheirKeywordsBaseListsAndConstraints()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenStruct("public readonly", "Point", "IEquatable<Point>", "where Point : new()");
        CSharpFile.CloseType();
        CSharpFile.OpenInterface("internal", "IStore<TKey>", "IReadable", "where TKey : struct");
        CSharpFile.CloseType();

        var expected = ExpectedText.Lines(
            "public readonly struct Point : IEquatable<Point>",
            "    where Point : new()",
            "{",
            "}",
            "internal interface IStore<TKey> : IReadable",
            "    where TKey : struct",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A record and a record struct with a body write their keywords, base lists and constraints.
    /// </summary>
    [Fact]
    public void ARecordAndARecordStructWithABodyWriteTheirKeywords()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenRecord("public", "Person(string Name)", "Entity", "where Entity : class");
        CSharpFile.CloseType();
        CSharpFile.OpenRecordStruct("internal readonly", "Pair<T>(T Left, T Right)", "IPair<T>", "where T : struct");
        CSharpFile.CloseType();

        var expected = ExpectedText.Lines(
            "public record Person(string Name) : Entity",
            "    where Entity : class",
            "{",
            "}",
            "internal readonly record struct Pair<T>(T Left, T Right) : IPair<T>",
            "    where T : struct",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A record and a record struct without a body are one statement ending in a semicolon, after the constraints when there
    /// are any.
    /// </summary>
    [Fact]
    public void ARecordWithoutABodyIsOneStatementEndingInASemicolon()
    {
        CSharpFile.Start(4);
        CSharpFile.Record("public", "Person(string Name, int Age)", "Entity");
        CSharpFile.Record("internal", "Wrapper<T>(T Value)", null, "where T : class");
        CSharpFile.RecordStruct("public", "Point(int X, int Y)");
        CSharpFile.RecordStruct("public readonly", "Box<T>(T Item)", "IBox", "where T : struct");

        var expected = ExpectedText.Lines(
            "public record Person(string Name, int Age) : Entity;",
            "internal record Wrapper<T>(T Value)",
            "    where T : class;",
            "public record struct Point(int X, int Y);",
            "public readonly record struct Box<T>(T Item) : IBox",
            "    where T : struct;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An enum writes its underlying type after a colon when it has one, and its members each end in a comma, with their
    /// value after an equals sign when they have one.
    /// </summary>
    [Fact]
    public void AnEnumWritesItsUnderlyingTypeAndItsMembers()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenEnum("public", "Level", "byte");
        CSharpFile.EnumMember("Low");
        CSharpFile.EnumMember("High", "10");
        CSharpFile.CloseType();
        CSharpFile.OpenEnum("internal", "Plain");
        CSharpFile.CloseType();

        var expected = ExpectedText.Lines(
            "public enum Level : byte",
            "{",
            "    Low,",
            "    High = 10,",
            "}",
            "internal enum Plain",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A delegate writes its return type, its name and its parameters, with the constraints on their own line before the
    /// semicolon.
    /// </summary>
    [Fact]
    public void ADelegateWritesItsParametersAndItsConstraintsBeforeTheSemicolon()
    {
        CSharpFile.Start(4);
        CSharpFile.Delegate(new MethodHead
        {
            Modifiers = "public",
            ReturnType = "TResult",
            Name = "Convert<TIn, TResult>",
            Parameters = "TIn input",
            Constraints = "where TIn : class"
        });
        CSharpFile.Delegate("internal", "void", "Notify", "string message");

        var expected = ExpectedText.Lines(
            "public delegate TResult Convert<TIn, TResult>(TIn input)",
            "    where TIn : class;",
            "internal delegate void Notify(string message);");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An attribute is written in brackets on its own line, with its target when it has one.
    /// </summary>
    [Fact]
    public void AnAttributeIsWrittenInBracketsOnItsOwnLine()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Attribute("Obsolete(\"use the new one\")");
        CSharpFile.Attribute("assembly: InternalsVisibleTo(\"Tests\")");

        var expected = ExpectedText.Lines(
            "    [Obsolete(\"use the new one\")]",
            "    [assembly: InternalsVisibleTo(\"Tests\")]");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}