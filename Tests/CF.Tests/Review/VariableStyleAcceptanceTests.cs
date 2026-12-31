using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using CF.Cli.Console;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The preferences for "var" of .editorconfig as a user meets them: the program built from these sources, started as its own
/// process on a disposable repository, with what it prints, the log it writes and the exit code it ends with.
/// </summary>
public sealed class VariableStyleAcceptanceTests
{
    private static string UseVar { get; } = "IDE0007";

    private static string UseType { get; } = "IDE0008";

    private static string ConfigPath { get; } = ".editorconfig";

    private static string OrderPath { get; } = "src/Order.cs";

    private static string MadePath { get; } = "src/Made/Order.cs";

    private static string PlainSettings { get; } = /*lang=json,strict*/ "{ \"rules\": [] }\n";

    private static string Top { get; } = "root = true\n[*.cs]\n";

    private static string BuiltIn { get; } = "csharp_style_var_for_built_in_types = ";

    private static string Apparent { get; } = "csharp_style_var_when_type_is_apparent = ";

    private static string Elsewhere { get; } = "csharp_style_var_elsewhere = ";

    private static string LeftOutNote { get; } = "Some variable types were left out of the style checks (IDE0007, IDE0008)";

    /// <summary>
    /// The three preferences ask for both forms at three severities, and two of them share an ID. The text gives the file,
    /// line and column of each finding, the prompt its title, its line and the code, and the log its place and where its rule
    /// comes from. One finding that blocks ends each of them with 1.
    /// </summary>
    [Fact]
    public void EachFormatTellsWhichFormAVariableShouldHaveAndWhere()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("formats");
            var source = Class("var count = 1;", "Order made = new Order();", "Order copy = made.Copy();");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("false:warning", "true:error", "true:suggestion"));
            repository.Write(OrderPath, source);

            var text = Run(sandbox, repository, 1, "--files", OrderPath);

            Assert.Contains("src/Order.cs(7,9): warning IDE0008: Use an explicit type instead of var.\n", text, StringComparison.Ordinal);
            Assert.Contains("src/Order.cs(8,9): error IDE0007: Use var instead of an explicit type.\n", text, StringComparison.Ordinal);
            Assert.Contains("src/Order.cs(9,9): warning IDE0007: Use var instead of an explicit type.\n", text, StringComparison.Ordinal);
            Assert.Contains("1 of 1 files reviewed: 1 blocking, 2 warning.", text, StringComparison.Ordinal);

            var prompt = Run(sandbox, repository, 1, "--files", OrderPath, "--format", "prompt");

            Assert.Contains("found 3 things in 1 file.", prompt, StringComparison.Ordinal);
            Assert.Contains(PromptBlock("IDE0008: Use an explicit type instead of var", "It only warns.", 7), prompt, StringComparison.Ordinal);
            Assert.Contains(PromptBlock("IDE0007: Use var instead of an explicit type", "It blocks a push.", 8), prompt, StringComparison.Ordinal);
            Assert.Contains(PromptBlock("IDE0007: Use var instead of an explicit type", "It only warns.", 9), prompt, StringComparison.Ordinal);
            Assert.Contains("\n>    8 |         Order made = new Order();\n", prompt, StringComparison.Ordinal);

            var log = Review(sandbox, repository, 1, "--files", OrderPath);

            Assert.Equal(
                new string[] { Place(OrderPath, source, "var count", "warning IDE0008"), Place(OrderPath, source, "Order made", "error IDE0007"), Place(OrderPath, source, "Order copy", "warning IDE0007") },
                Told(log));
            Assert.Equal(2, log.Tool.Driver.Rules.Count);

            foreach(var rule in log.Tool.Driver.Rules)
            {
                Assert.Equal(".editorconfig", rule.Properties.Source);
            }
        }
    }

    /// <summary>
    /// A preference is checked only when it is written and has a severity, each kind of variable goes by its own, and the
    /// line of an ID comes before the one of the category and before the word after the value. A type that "var" would change
    /// is never reported.
    /// </summary>
    /// <param name="lines">The lines of the .editorconfig, parted by "|".</param>
    /// <param name="exitCode">What the review ends with.</param>
    /// <param name="expected">The variables reported, each with its ID and level.</param>
    [Theory]
    [InlineData("csharp_style_var_for_built_in_types = true|csharp_style_var_when_type_is_apparent = true|csharp_style_var_elsewhere = false", 0, "")]
    [InlineData("dotnet_diagnostic.IDE0007.severity = error|dotnet_diagnostic.IDE0008.severity = error", 0, "")]
    [InlineData("csharp_style_var_for_built_in_types = true:error|csharp_style_var_when_type_is_apparent = false:warning|csharp_style_var_elsewhere = false:suggestion", 1, "total IDE0007 error, built IDE0008 warning, other IDE0008 warning")]
    [InlineData("csharp_style_var_for_built_in_types = true:warning|csharp_style_var_when_type_is_apparent = true:none|csharp_style_var_elsewhere = false:warning|dotnet_diagnostic.IDE0007.severity = error", 1, "total IDE0007 error, other IDE0008 warning")]
    [InlineData("csharp_style_var_for_built_in_types = false|csharp_style_var_when_type_is_apparent = true|csharp_style_var_elsewhere = true|dotnet_analyzer_diagnostic.category-Style.severity = warning|dotnet_diagnostic.IDE0008.severity = none", 0, "made IDE0007 warning, copy IDE0007 warning")]
    public void OnlyAWrittenPreferenceWithASeverityIsChecked(string lines, int exitCode, string expected)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("settings");
            var source = Class("int total = 1;", "var count = total;", "Order made = new Order();", "var built = new Order();", "Order copy = made.Copy();", "var other = built.Copy();", "long size = 1;");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + lines.Replace('|', '\n') + "\n");
            repository.Write(OrderPath, source);

            var told = new List<string>();

            foreach(var result in Review(sandbox, repository, exitCode, "--files", OrderPath).Results)
            {
                told.Add(VariableOf(source, result) + " " + result.RuleId + " " + result.Level);
            }

            Assert.Equal(expected, string.Join(", ", told));
        }
    }

    /// <summary>
    /// One preference is on and the other two are off, in a file that breaks all three and has a loop over a type the review
    /// did not find. Only the variable of the preference that is on is reported, and the loop is not mentioned. With its
    /// preference on, the loop is what the note is about.
    /// </summary>
    [Fact]
    public void ADisabledPreferenceGivesNoFindingAndNoNoteBesideAnActiveOne()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("one-active");
            var source = Class("int total = 1;", "Order made = new Order();", "Order copy = made.Copy();", "foreach(Order item in Shelf.All()) { }");
            var made = Place(OrderPath, source, "Order made", "warning IDE0007");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("true:none", "true:warning", "true:none"));
            repository.Write(OrderPath, source);

            var one = Review(sandbox, repository, 0, "--files", OrderPath);

            Assert.Equal(new string[] { made }, Told(one));
            Assert.DoesNotContain(LeftOutNote, one.Properties.Summary, StringComparison.Ordinal);

            repository.Write(ConfigPath, Top + Preferences("true:none", "true:warning", "true:warning"));

            var two = Review(sandbox, repository, 0, "--files", OrderPath);

            Assert.Equal(new string[] { made, Place(OrderPath, source, "Order copy", "warning IDE0007") }, Told(two));
            Assert.Contains(LeftOutNote, two.Properties.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A nested file turns one preference round and leaves the other two as the file above has them, so the same code is
    /// reported differently in the two folders. A folder marked as generated is left out. The folder review and the review
    /// of the named files agree.
    /// </summary>
    [Fact]
    public void ANestedFileChangesOnePreferenceAlone()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("nested");
            var source = Class("int total = 1;", "Order made = new Order();", "Order copy = made.Copy();", "var other = made.Copy();");
            var expected = new string[]
            {
                Place("Order.cs", source, "int total", "warning IDE0007"),
                Place("Order.cs", source, "Order made", "error IDE0007"),
                Place("Order.cs", source, "Order copy", "warning IDE0007"),
                Place(OrderPath, source, "int total", "warning IDE0007"),
                Place(OrderPath, source, "Order made", "error IDE0007"),
                Place(OrderPath, source, "var other", "error IDE0008")
            };

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("true:warning", "true:error", "true:warning"));
            repository.Write("src/.editorconfig", "[*.cs]\n" + Elsewhere + "false:error\n");
            repository.Write("made/.editorconfig", "[*.cs]\ngenerated_code = true\n");
            repository.Write("Order.cs", source);
            repository.Write(OrderPath, source.Replace("namespace Shop;", "namespace Shop.Inner;", StringComparison.Ordinal));
            repository.Write("made/Order.cs", source.Replace("namespace Shop;", "namespace Shop.Made;", StringComparison.Ordinal));
            repository.Commit("initial");

            Assert.Equal(expected, Told(Review(sandbox, repository, 1, "--files", "Order.cs", OrderPath, "made/Order.cs")));
            Assert.Equal(expected, Told(Review(sandbox, repository, 1, "--all")));
        }
    }

    /// <summary>
    /// The settings and the code are staged and then edited again, and the two versions ask for opposite forms. Each review
    /// reports the variable its own version adds, by its own version of the preferences: not the loop whose body changed, and
    /// not the variable beside the change. Once committed, a range and a push still go by the settings of the commit.
    /// </summary>
    [Fact]
    public void EachVersionOfTheCodeIsJudgedByItsOwnPreferencesAndOnlyWhereItChanged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("two-versions");
            var staged = Class("Order made = new Order();", "foreach(Order item in all)", "{", "    item.Copy();", "}", "", "Order second = made.Copy();");
            var working = Class("Order made = new Order();", "foreach(Order item in all)", "{", "    item.Copy().Copy();", "}", "", "Order second = made.Copy();", "var third = made.Copy();");
            var second = new string[] { Place(OrderPath, staged, "Order second", "error IDE0007") };

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("true:suggestion", "true:suggestion", "true:suggestion"));
            repository.Write(OrderPath, Class("Order made = new Order();", "foreach(Order item in all)", "{", "}"));
            repository.Commit("initial");
            repository.Git("push", "-q", "-u", "origin", "main");
            repository.Write(ConfigPath, Top + Preferences("true:error", "true:error", "true:error"));
            repository.Write(OrderPath, staged);
            repository.Git("add", "-A");
            repository.Write(ConfigPath, Top + Preferences("false:warning", "false:warning", "false:warning"));
            repository.Write(OrderPath, working);

            Assert.Equal(second, Told(Review(sandbox, repository, 1, "--staged")));
            Assert.Equal(new string[] { Place(OrderPath, working, "var third", "warning IDE0008") }, Told(Review(sandbox, repository, 0, "--unstaged")));

            repository.Git("commit", "-q", "-m", "a second order");

            Assert.Equal(second, Told(Review(sandbox, repository, 1, "--base", "HEAD~1")));
            Assert.Equal(second, Told(Review(sandbox, repository, 1, "--push")));
        }
    }

    /// <summary>
    /// A folder excluded by the program's own command is left out of the review of the repository, of named files and of a
    /// staged change, while the same code beside it is reported.
    /// </summary>
    [Fact]
    public void AnExcludedFolderIsLeftOutOfEveryReview()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("excluded");
            var committed = Class("Order made = new Order();");
            var staged = Class("Order made = new Order();", "Order built = new Order();");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("true:error", "true:error", "true:error"));
            WriteTwice(repository, committed);

            var excluded = sandbox.RunProgram(repository.Folder, "settings", "exclude-folder", "**/Made");

            Assert.True(excluded.ExitCode == 0, Describe("settings", excluded));
            repository.Commit("initial");

            var made = new string[] { Place(OrderPath, committed, "Order made", "error IDE0007") };

            Assert.Equal(made, Told(Review(sandbox, repository, 1, "--all")));
            Assert.Equal(made, Told(Review(sandbox, repository, 1, "--files", OrderPath, MadePath)));
            Assert.Empty(Told(Review(sandbox, repository, 0, "--files", MadePath)));

            WriteTwice(repository, staged);
            repository.Git("add", "-A");

            Assert.Equal(new string[] { Place(OrderPath, staged, "Order built", "error IDE0007") }, Told(Review(sandbox, repository, 1, "--staged")));
        }
    }

    /// <summary>
    /// A comment with a reason sets the variable on its line or on the line below aside: it stays in the log with the reason
    /// and does not block. The compiler's own ways to silence a warning, a directive and an attribute, set nothing aside.
    /// </summary>
    [Fact]
    public void AnAllowCommentSetsAVariableAsideAndADirectiveDoesNot()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("allowed");
            var source = Class(
                "Order made = new Order(); // commitfence:allow IDE0007: shown in the manual",
                "// commitfence:allow IDE0007: shown there too",
                "Order built = new Order();",
                "#pragma warning disable IDE0007",
                "Order copy = made.Copy();",
                "#pragma warning restore IDE0007")
                .Replace("    public void Fill", "    [System.Diagnostics.CodeAnalysis.SuppressMessage(\"Style\", \"IDE0007\")]\n    public void Fill", StringComparison.Ordinal);

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("true:error", "true:error", "true:warning"));
            repository.Write(OrderPath, source);

            Assert.Equal(
                new string[]
                {
                    Place(OrderPath, source, "Order copy", "warning IDE0007"),
                    Place(OrderPath, source, "Order made", "error IDE0007, set aside, shown in the manual"),
                    Place(OrderPath, source, "Order built", "error IDE0007, set aside, shown there too")
                },
                Told(Review(sandbox, repository, 0, "--files", OrderPath)));
        }
    }

    /// <summary>
    /// Two files take their values from a factory in a third. Reviewed by name without it, they pass with one note and no
    /// advice. The review of the repository reads the factory, reports both forms in both files and has nothing to note.
    /// </summary>
    [Fact]
    public void AVariableThatRestsOnAFileNotNamedIsNotedOnceAndReportedByTheWholeReview()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("sibling");
            var source = Class("Order made = Factory.Create();", "var count = Factory.Count();");
            var other = source.Replace("class Order", "class Basket", StringComparison.Ordinal);

            repository.WriteProject(PlainSettings);
            repository.Write(ConfigPath, Top + Preferences("false:error", "true:warning", "true:warning"));
            repository.Write(OrderPath, source);
            repository.Write("src/Basket.cs", other);
            repository.Write("src/Factory.cs", "namespace Shop;\n\npublic static class Factory\n{\n    public static Order Create() { return new Order(); }\n    public static int Count() { return 1; }\n}\n");
            repository.Commit("initial");

            var named = Review(sandbox, repository, 0, "--files", OrderPath, "src/Basket.cs");
            var summary = named.Properties.Summary;

            Assert.Empty(Told(named));
            Assert.Contains(LeftOutNote, summary, StringComparison.Ordinal);
            Assert.Equal(summary.Length - LeftOutNote.Length, summary.Replace(LeftOutNote, string.Empty, StringComparison.Ordinal).Length);

            var whole = Review(sandbox, repository, 1, "--all");

            Assert.Equal(
                new string[]
                {
                    Place("src/Basket.cs", other, "Order made", "warning IDE0007"),
                    Place("src/Basket.cs", other, "var count", "error IDE0008"),
                    Place(OrderPath, source, "Order made", "warning IDE0007"),
                    Place(OrderPath, source, "var count", "error IDE0008")
                },
                Told(whole));
            Assert.DoesNotContain(LeftOutNote, whole.Properties.Summary, StringComparison.Ordinal);
        }
    }

    private static string Preferences(string builtIn, string apparent, string elsewhere)
    {
        return BuiltIn + builtIn + "\n" + Apparent + apparent + "\n" + Elsewhere + elsewhere + "\n";
    }

    /// <summary>
    /// A class with the lines in the body of a method, from line 7.
    /// </summary>
    private static string Class(params string[] lines)
    {
        return "namespace Shop;\n\npublic class Order\n{\n    public void Fill(Order[] all)\n    {\n        " + string.Join("\n        ", lines)
            + "\n    }\n\n    public Order Copy() { return this; }\n}\n";
    }

    private static void WriteTwice(SandboxRepository repository, string text)
    {
        repository.Write(OrderPath, text);
        repository.Write(MadePath, text.Replace("namespace Shop;", "namespace Shop.Made;", StringComparison.Ordinal));
    }

    private static string PromptBlock(string heading, string effect, int line)
    {
        return heading + "\n" + effect + "\nWhere: " + OrderPath + ", line " + line.ToString(CultureInfo.InvariantCulture) + "\n";
    }

    /// <summary>
    /// Runs a review that ends with the exit code. Returns what it prints, with line feeds.
    /// </summary>
    private static string Run(GitSandbox sandbox, SandboxRepository repository, int exitCode, params string[] scope)
    {
        var arguments = new List<string> { "review" };

        arguments.AddRange(scope);

        var review = sandbox.RunProgram(repository.Folder, arguments.ToArray());

        Assert.True(review.ExitCode == exitCode, Describe(scope[0], review));

        return review.Output.ReplaceLineEndings("\n");
    }

    /// <summary>
    /// Runs a review that covers every file it was given and ends with the exit code. Returns its log.
    /// </summary>
    private static SarifRun Review(GitSandbox sandbox, SandboxRepository repository, int exitCode, params string[] scope)
    {
        var arguments = new List<string>(scope) { "--format", "sarif" };
        var output = Run(sandbox, repository, exitCode, arguments.ToArray());
        var log = Assert.IsType<SarifLog>(JsonSerializer.Deserialize(output, SarifJsonContext.Default.SarifLog));
        var run = Assert.Single(log.Runs);

        Assert.Empty(run.Properties.Coverage.Entries);

        return run;
    }

    /// <summary>
    /// Every finding of a log with its place, level and ID, in the order of the log, which has those set aside last. Its message is the one of its ID.
    /// </summary>
    private static List<string> Told(SarifRun run)
    {
        var told = new List<string>();

        foreach(var result in run.Results)
        {
            var location = Assert.Single(result.Locations).PhysicalLocation;
            var aside = result.Suppressions == null ? "" : ", set aside, " + Assert.Single(result.Suppressions).Justification;
            var wantsVar = string.CompareOrdinal(result.RuleId, UseVar) == 0;

            Assert.Equal(wantsVar ? UseVar : UseType, result.RuleId);
            Assert.Equal(wantsVar ? "Use var instead of an explicit type." : "Use an explicit type instead of var.", result.Message.Text);
            told.Add(PlaceOf(location.ArtifactLocation.Uri, location.Region.StartLine, location.Region.StartColumn.GetValueOrDefault()) + " " + result.Level + " " + result.RuleId + aside);
        }

        return told;
    }

    /// <summary>
    /// A finding at the first place where the text holds the declaration.
    /// </summary>
    private static string Place(string file, string text, string declaration, string finding)
    {
        var before = text.AsSpan(0, text.AsSpan().IndexOf(declaration, StringComparison.Ordinal));

        return PlaceOf(file, ReviewSources.LineOf(text, declaration), before.Length - before.LastIndexOf('\n')) + " " + finding;
    }

    private static string PlaceOf(string file, int line, int column)
    {
        return file + "(" + line.ToString(CultureInfo.InvariantCulture) + "," + column.ToString(CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>
    /// The name of the variable whose type a finding is at: the word after the type.
    /// </summary>
    private static string VariableOf(string source, SarifResult result)
    {
        var region = Assert.Single(result.Locations).PhysicalLocation.Region;
        var rest = source.AsSpan();

        for(var i = 1; i < region.StartLine; i++)
        {
            rest = rest.Slice(rest.IndexOf('\n') + 1);
        }

        rest = rest.Slice(region.StartColumn.GetValueOrDefault() - 1);
        rest = rest.Slice(rest.IndexOf(' ') + 1);

        return rest.Slice(0, rest.IndexOf(' ')).ToString();
    }

    private static string Describe(string what, ProcessResult result)
    {
        return $"{what} ended with {result.ExitCode}:{Environment.NewLine}{result.Output}{result.Error}";
    }
}