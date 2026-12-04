using System;
using System.IO;
using CF.Analysis;
using CF.Core.Code;
using CF.Core.Rules;
using CF.Tests.Analysis.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks the third way in: one file read from disk and judged as one unit, with its own name and folder known.
/// </summary>
public sealed class CodeAnalyzerFileTests
{
    private static string TopLevel { get; } = """
        System.Console.WriteLine("Hello");
        """;

    private static string WrongName { get; } = """
        namespace Sample;

        public class Invoice
        {
        }
        """;

    private static string JsonContext { get; } = """
        namespace Sample;

        public partial class AppContext : JsonSerializerContext
        {
        }
        """;

    /// <summary>
    /// The rule that Program.cs declares a class judges the file by its name on disk: the same text is found in Program.cs,
    /// under the file's full path, and not in Other.cs.
    /// </summary>
    [Fact]
    public void AFileIsJudgedByItsNameOnDisk()
    {
        using(var folder = new TestFolder())
        {
            var program = Write(folder, "Program.cs", TopLevel);
            var other = Write(folder, "Other.cs", TopLevel);
            var rules = ProductRules.Only("CR21-1");

            var found = CodeAnalyzer.AnalyzeFile(program, rules);

            Assert.Equal(program, Assert.Single(found).File);
            Assert.Empty(CodeAnalyzer.AnalyzeFile(other, rules));
        }
    }

    /// <summary>
    /// A file whose name is not its type's is found by the rule of the name; the same text as a fragment has no name and is
    /// not judged by it.
    /// </summary>
    [Fact]
    public void AFileNamedUnlikeItsTypeIsFoundAndTheSameFragmentIsNot()
    {
        using(var folder = new TestFolder())
        {
            var order = Write(folder, "Order.cs", WrongName);
            var rules = ProductRules.Only("CR22-2");

            var found = CodeAnalyzer.AnalyzeFile(order, rules);

            Assert.Equal(order, Assert.Single(found).File);
            Assert.Empty(CodeAnalyzer.AnalyzeFragment(WrongName, rules));
        }
    }

    /// <summary>
    /// A class's folder inside its project is told from the project folder the caller gives, so a JsonSerializerContext is
    /// found outside the JsonContexts folder of its project and not inside it; with no project folder the rule is not judged.
    /// </summary>
    [Fact]
    public void AClassIsJudgedByItsFolderInItsProject()
    {
        using(var folder = new TestFolder())
        {
            Directory.CreateDirectory(Path.Combine(folder.Path, "JsonContexts"));

            var inside = Write(folder, Path.Combine("JsonContexts", "AppContext.cs"), JsonContext);
            var outside = Write(folder, "AppContext.cs", JsonContext);
            var rules = ProductRules.Only("CR24-1");

            Assert.Empty(CodeAnalyzer.AnalyzeFile(inside, new ProjectContext(folder.Path, null, null, null), rules));
            Assert.Equal(outside, Assert.Single(CodeAnalyzer.AnalyzeFile(outside, new ProjectContext(folder.Path, null, null, null), rules)).File);
            Assert.Empty(CodeAnalyzer.AnalyzeFile(outside, rules));
        }
    }

    /// <summary>
    /// A missing file and a missing argument are errors, and a file with a syntax error is never reported as clean: the error
    /// names the file.
    /// </summary>
    [Fact]
    public void AMissingFileOrArgumentThrowsAndABrokenFileIsNeverClean()
    {
        using(var folder = new TestFolder())
        {
            var rules = ProductRules.Only("CR21-1");
            var bad = Write(folder, "Bad.cs", "public class Broken {");
            var absent = Path.Combine(folder.Path, "Absent.cs");

            var withoutFile = (ArgumentNullException)null;
            var withoutRules = (ArgumentNullException)null;
            var missing = (FileNotFoundException)null;
            var broken = (CodeReadException)null;

            try
            {
                CodeAnalyzer.AnalyzeFile(null, rules);
            }
            catch(ArgumentNullException exception)
            {
                withoutFile = exception;
            }

            try
            {
                CodeAnalyzer.AnalyzeFile(bad, null);
            }
            catch(ArgumentNullException exception)
            {
                withoutRules = exception;
            }

            try
            {
                CodeAnalyzer.AnalyzeFile(absent, rules);
            }
            catch(FileNotFoundException exception)
            {
                missing = exception;
            }

            try
            {
                CodeAnalyzer.AnalyzeFile(bad, rules);
            }
            catch(CodeReadException exception)
            {
                broken = exception;
            }

            Assert.NotNull(withoutFile);
            Assert.NotNull(withoutRules);
            Assert.NotNull(missing);
            Assert.NotNull(broken);
            Assert.DoesNotContain(bad, broken.Message, StringComparison.Ordinal);
            Assert.Equal(1, broken.Line);
        }
    }

    private static string Write(TestFolder folder, string name, string text)
    {
        var path = Path.Combine(folder.Path, name);

        File.WriteAllText(path, text);

        return path;
    }
}