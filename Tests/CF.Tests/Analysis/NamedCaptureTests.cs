using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks one file judged from the text the caller read earlier: the text is judged as the file at its path, with the
/// file's name and folder and its project, exactly as the same file read from disk, and the file is never opened.
/// </summary>
public sealed class NamedCaptureTests
{
    private static string NamedLikeFile { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "NAMED", "language": "csharp", "for": "class", "severity": "block", "title": "A class is named like its file", "require": { "isNamedLikeFile": true } } ] }
        """;

    private static string ProgramDeclaresAType { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "PROGRAM", "language": "csharp", "for": "file", "severity": "block", "title": "Program.cs declares a type", "where": { "name": "Program.cs" }, "require": { "typesInFile": { "atLeast": 1 } } } ] }
        """;

    private static string InJsonContexts { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "CONTEXTS", "language": "csharp", "for": "class", "severity": "block", "title": "A JsonSerializerContext lives in the JsonContexts folder", "where": { "baseTypes": { "matches": "*JsonSerializerContext*" } }, "require": { "folderInProject": "/JsonContexts" } } ] }
        """;

    private static string TopLevel { get; } = """
        System.Console.WriteLine("Hello");
        """;

    private static string WrongName { get; } = """
        namespace Sample;

        public class Invoice
        {
        }
        """;

    private static string RightName { get; } = """
        namespace Sample;

        public class Order
        {
        }
        """;

    private static string JsonContext { get; } = """
        namespace Sample;

        public partial class AppContext : JsonSerializerContext
        {
        }
        """;

    private static string Broken { get; } = "namespace Sample;\n\npublic class Broken {\n";

    // a statement that lacks its last semicolon: a script can be read so, a file cannot
    private static string ScriptOnly { get; } = "var count = 1; System.Console.WriteLine(count)";

    /// <summary>
    /// The rule that reads the file's name finds the captured text under the name it breaks and not under the name it
    /// follows, as it finds the same text read from disk; the same text as a fragment has no name and is not judged by it.
    /// </summary>
    [Fact]
    public void ACaptureIsJudgedByTheNameOfItsFileAsTheFileOnDiskIs()
    {
        using(var folder = new TestFolder())
        {
            var order = Write(folder, "Order.cs", WrongName);
            var invoice = Write(folder, "Invoice.cs", WrongName);
            var rules = Rules(NamedLikeFile);

            var named = CodeAnalyzer.AnalyzeFile(order, null, rules);
            var captured = CodeAnalyzer.AnalyzeFile(order, WrongName, null, rules);

            Assert.Equal(order, Assert.Single(captured).File);
            AssertSameFindings(named, captured);
            Assert.Empty(CodeAnalyzer.AnalyzeFile(invoice, WrongName, null, rules));
            Assert.Empty(CodeAnalyzer.AnalyzeFragment(WrongName, rules));
        }
    }

    /// <summary>
    /// The rule that Program.cs declares a type finds top-level code captured under Program.cs and not under Other.cs, as it
    /// does for the files on disk.
    /// </summary>
    [Fact]
    public void TheRuleOfProgramFileJudgesTheCaptureByItsName()
    {
        using(var folder = new TestFolder())
        {
            var program = Write(folder, "Program.cs", TopLevel);
            var other = Write(folder, "Other.cs", TopLevel);
            var rules = Rules(ProgramDeclaresAType);

            AssertSameFindings(CodeAnalyzer.AnalyzeFile(program, null, rules), CodeAnalyzer.AnalyzeFile(program, TopLevel, null, rules));
            Assert.Single(CodeAnalyzer.AnalyzeFile(program, TopLevel, null, rules));
            Assert.Empty(CodeAnalyzer.AnalyzeFile(other, TopLevel, null, rules));
        }
    }

    /// <summary>
    /// A class's folder inside its project is told from the captured file's path and the project the caller gives, as for
    /// the file on disk: found outside the JsonContexts folder, not inside it, and not judged without a project.
    /// </summary>
    [Fact]
    public void ACaptureIsJudgedByItsFolderInItsProjectAsTheFileOnDiskIs()
    {
        using(var folder = new TestFolder())
        {
            var inside = Write(folder, Path.Combine("JsonContexts", "AppContext.cs"), JsonContext);
            var outside = Write(folder, "AppContext.cs", JsonContext);
            var project = new ProjectContext(folder.Path, null, null, null);
            var rules = Rules(InJsonContexts);

            Assert.Empty(CodeAnalyzer.AnalyzeFile(inside, JsonContext, project, rules));
            AssertSameFindings(CodeAnalyzer.AnalyzeFile(outside, project, rules), CodeAnalyzer.AnalyzeFile(outside, JsonContext, project, rules));
            Assert.Equal(outside, Assert.Single(CodeAnalyzer.AnalyzeFile(outside, JsonContext, project, rules)).File);
            Assert.Empty(CodeAnalyzer.AnalyzeFile(outside, JsonContext, null, rules));
        }
    }

    /// <summary>
    /// What is judged is the captured text, never what the disk holds now at the path: a breaking capture over a clean file
    /// is found, a clean capture over a breaking file is clean, and a capture whose file is gone is still judged by its name.
    /// </summary>
    [Fact]
    public void TheCaptureIsJudgedWhateverTheDiskHoldsAtThePath()
    {
        using(var folder = new TestFolder())
        {
            var clean = Write(folder, "Order.cs", RightName);
            var breaking = Write(folder, Path.Combine("Other", "Order.cs"), WrongName);
            var gone = Path.Combine(folder.Path, "Gone", "Order.cs");
            var rules = Rules(NamedLikeFile);

            Assert.Empty(CodeAnalyzer.AnalyzeFile(clean, null, rules));
            Assert.Equal(clean, Assert.Single(CodeAnalyzer.AnalyzeFile(clean, WrongName, null, rules)).File);
            Assert.Single(CodeAnalyzer.AnalyzeFile(breaking, null, rules));
            Assert.Empty(CodeAnalyzer.AnalyzeFile(breaking, RightName, null, rules));
            Assert.False(File.Exists(gone));
            Assert.Equal(gone, Assert.Single(CodeAnalyzer.AnalyzeFile(gone, WrongName, null, rules)).File);
        }
    }

    /// <summary>
    /// A captured text with a syntax error is refused as the same file on disk is, at the same place and without naming the
    /// file, even when the disk holds a clean file or nothing at the path.
    /// </summary>
    [Fact]
    public void ABrokenCaptureIsRefusedAsTheBrokenFileIs()
    {
        using(var folder = new TestFolder())
        {
            var bad = Write(folder, "Bad.cs", Broken);
            var clean = Write(folder, "Order.cs", RightName);
            var gone = Path.Combine(folder.Path, "Gone.cs");
            var rules = Rules(NamedLikeFile);

            var fromDisk = Assert.Throws<CodeReadException>(new NamedCaptureCall(bad, null, rules).Run);
            var overClean = Assert.Throws<CodeReadException>(new NamedCaptureCall(clean, Broken, rules).Run);
            var overNothing = Assert.Throws<CodeReadException>(new NamedCaptureCall(gone, Broken, rules).Run);

            Assert.Equal(fromDisk.Line, overClean.Line);
            Assert.Equal(fromDisk.Column, overClean.Column);
            Assert.Equal(fromDisk.Line, overNothing.Line);
            Assert.DoesNotContain(clean, overClean.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A captured file is read as a file, never as a script: a statement that lacks its last semicolon, which a fragment may
    /// be, is refused, while the same text as a fragment is judged.
    /// </summary>
    [Fact]
    public void ACaptureIsNeverReadAsAScript()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "Script.cs");
            var rules = Rules(NamedLikeFile);

            Assert.NotNull(CodeAnalyzer.AnalyzeFragment(ScriptOnly, rules));
            Assert.Throws<CodeReadException>(new NamedCaptureCall(path, ScriptOnly, rules).Run);
        }
    }

    /// <summary>
    /// The path, the text and the rules are needed.
    /// </summary>
    [Fact]
    public void AMissingArgumentThrows()
    {
        var rules = Rules(NamedLikeFile);

        Assert.Throws<ArgumentNullException>(new NamedCaptureCall(null, RightName, rules).Run);
        Assert.Throws<ArgumentNullException>(new NamedCaptureCall("Order.cs", null, rules).RunWithText);
        Assert.Throws<ArgumentNullException>(new NamedCaptureCall("Order.cs", RightName, null).Run);
    }

    private static IReadOnlyList<RuleDefinition> Rules(string settings)
    {
        return RulesFixture.Parse(settings).ActiveRules;
    }

    private static void AssertSameFindings(IReadOnlyList<Finding> expected, IReadOnlyList<Finding> actual)
    {
        Assert.Equal(expected.Count, actual.Count);

        for(var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].RuleId, actual[i].RuleId);
            Assert.Equal(expected[i].File, actual[i].File);
            Assert.Equal(expected[i].Line, actual[i].Line);
            Assert.Equal(expected[i].Column, actual[i].Column);
            Assert.Equal(expected[i].Message, actual[i].Message);
        }
    }

    private static string Write(TestFolder folder, string name, string text)
    {
        var path = Path.Combine(folder.Path, name);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);

        return path;
    }

    /// <summary>
    /// One call of the analysis of a file, kept to be made later: with a text it is the named capture, and with none it is
    /// the file read from disk.
    /// </summary>
    private sealed class NamedCaptureCall
    {
        private readonly string _file;
        private readonly string _text;
        private readonly IReadOnlyList<RuleDefinition> _rules;

        public NamedCaptureCall(string file, string text, IReadOnlyList<RuleDefinition> rules)
        {
            _file = file;
            _text = text;
            _rules = rules;
        }

        public void Run()
        {
            if(_text == null)
            {
                CodeAnalyzer.AnalyzeFile(_file, null, _rules);
            }
            else
            {
                CodeAnalyzer.AnalyzeFile(_file, _text, null, _rules);
            }
        }

        public void RunWithText()
        {
            CodeAnalyzer.AnalyzeFile(_file, _text, null, _rules);
        }
    }
}