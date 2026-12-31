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
/// The naming rules of .editorconfig as a user meets them: the program built from these sources, started as its own process
/// on a disposable repository, and the name, the place and the rule its SARIF log gives for each finding.
/// </summary>
public sealed class NamingAcceptanceTests
{
    private static string Id { get; } = "IDE1006";

    private static string ConfigPath { get; } = ".editorconfig";

    private static string OrderPath { get; } = "src/Order.cs";

    private static string PlainSettings { get; } = /*lang=json,strict*/ "{ \"rules\": [] }\n";

    private static string Top { get; } = "root = true\n[*.cs]\n";

    private static string LeftOutNote { get; } = "Some names were left out of the check of the naming rules (IDE1006)";

    /// <summary>
    /// The settings and the code are both staged and then edited again. The two versions of the rule want prefixes that
    /// exclude each other: the staged review blocks on the staged name that lacks the staged prefix, and the unstaged review
    /// warns of the name on disk that lacks the prefix on disk.
    /// </summary>
    [Fact]
    public void EachVersionOfTheCodeIsJudgedByItsOwnVersionOfTheRules()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("two-versions");
            var staged = Class("private int First;", "private int _count;", "private int m_count;");
            var working = Class("private int First;", "private int _count;", "private int m_count;", "private int _total;", "private int m_total;");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Fields("suggestion", "_"));
            repository.Write(OrderPath, Class("private int First;"));
            repository.Commit("initial");
            repository.Write(ConfigPath, Top + Fields("error", "_"));
            repository.Write(OrderPath, staged);
            repository.Git("add", "-A");
            repository.Write(ConfigPath, Top + Fields("warning", "m_"));
            repository.Write(OrderPath, working);

            Assert.Equal(
                new string[] { Place(OrderPath, staged, "m_count") + " error: The name 'm_count' does not follow the naming rule 'fields': camel case, prefix '_'." },
                Told(Review(sandbox, repository, 1, "--staged")));

            Assert.Equal(
                new string[] { Place(OrderPath, working, "_total") + " warning: The name '_total' does not follow the naming rule 'fields': camel case, prefix 'm_'." },
                Told(Review(sandbox, repository, 0, "--unstaged")));
        }
    }

    /// <summary>
    /// One change edits the body of a method with a bad name and gives another method a new bad name. Every review of the
    /// change reports the new name alone, while the file as a whole has both. A range and a push are judged by the rules of
    /// the commit, although the rule is turned off on disk by then.
    /// </summary>
    [Fact]
    public void AChangeIsReportedForTheNamesItWritesAndNotForTheBodiesItEdits()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("changed-names");
            var changed = Class("public int run() { return\n        2; }", "public int halt() { return 1; }");
            var ran = Place(OrderPath, changed, "run") + " error: The name 'run' does not follow the naming rule 'methods': Pascal case.";
            var halted = Place(OrderPath, changed, "halt") + " error: The name 'halt' does not follow the naming rule 'methods': Pascal case.";

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Rule("methods", "error", "method", "pascal_case"));
            repository.Write(OrderPath, Class("public int run() { return\n        1; }", "public int stop() { return 1; }"));
            repository.Commit("initial");
            repository.Git("push", "-q", "-u", "origin", "main");
            repository.Write(OrderPath, changed);

            Assert.Equal(new string[] { ran, halted }, Told(Review(sandbox, repository, 1, "--files", OrderPath)));
            Assert.Equal(new string[] { halted }, Told(Review(sandbox, repository, 1, "--unstaged")));

            repository.Git("add", "-A");

            Assert.Equal(new string[] { halted }, Told(Review(sandbox, repository, 1, "--staged")));

            repository.Commit("a new name");
            repository.Write(ConfigPath, Top + Rule("methods", "none", "method", "pascal_case"));

            Assert.Equal(new string[] { halted }, Told(Review(sandbox, repository, 1, "--base", "HEAD~1")));
            Assert.Equal(new string[] { halted }, Told(Review(sandbox, repository, 1, "--push")));
            Assert.Empty(Told(Review(sandbox, repository, 0, "--files", OrderPath)));
        }
    }

    /// <summary>
    /// Two rules are broken in one file, and each finding tells its own under the ID they share, in a review of the folder
    /// and of named files. A nested file changes the severity of one of them alone. The narrower rule for constants is
    /// turned off, and the rule for all fields does not take them over. A file marked as generated is left out.
    /// </summary>
    [Fact]
    public void EachRuleOfAFileIsToldWithItsOwnMessagePlaceAndSeverity()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("two-rules");
            var source = Class("private const int Limit = 1;", "private int Total;", "public void run() { }");
            var constants = Rule("constants", "none", "field", "all_upper") + "dotnet_naming_symbols.constants.required_modifiers = const\n";
            var broken = new string[]
            {
                Place("Order.cs", source, "Total") + " error: The name 'Total' does not follow the naming rule 'fields': camel case, prefix '_'.",
                Place("Order.cs", source, "run") + " warning: The name 'run' does not follow the naming rule 'methods': Pascal case.",
                Place(OrderPath, source, "Total") + " error: The name 'Total' does not follow the naming rule 'fields': camel case, prefix '_'.",
                Place(OrderPath, source, "run") + " error: The name 'run' does not follow the naming rule 'methods': Pascal case."
            };

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Fields("error", "_") + constants + Rule("methods", "warning", "method", "pascal_case"));
            repository.Write("src/.editorconfig", "[*.cs]\ndotnet_naming_rule.methods.severity = error\n");
            repository.Write("made/.editorconfig", "[*.cs]\ngenerated_code = true\n");
            repository.Write("Order.cs", source);
            repository.Write(OrderPath, source);
            repository.Write("made/Order.cs", source);
            repository.Commit("initial");

            var whole = Review(sandbox, repository, 1, "--all");

            Assert.Equal(broken, Told(whole));
            Assert.Equal(Id, Assert.Single(whole.Tool.Driver.Rules).Id);
            Assert.Equal(broken, Told(Review(sandbox, repository, 1, "--files", "Order.cs", OrderPath, "made/Order.cs")));
        }
    }

    /// <summary>
    /// A comment with a reason sets the one name beside it aside: the finding that would block stays in the log with the
    /// reason, and the other name of the same ID is still reported.
    /// </summary>
    [Fact]
    public void AnAllowCommentSetsOneNameAside()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("allowed-name");
            var source = Class("private int Total; // commitfence:allow IDE1006: the file format asks for it", "public void run() { }");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + Fields("error", "_") + Rule("methods", "warning", "method", "pascal_case"));
            repository.Write(OrderPath, source);
            repository.Commit("initial");

            var run = Review(sandbox, repository, 0, "--files", OrderPath);

            Assert.Equal(
                new string[]
                {
                    Place(OrderPath, source, "Total") + " error, set aside, the file format asks for it: The name 'Total' does not follow the naming rule 'fields': camel case, prefix '_'.",
                    Place(OrderPath, source, "run") + " warning: The name 'run' does not follow the naming rule 'methods': Pascal case."
                },
                Told(run));
        }
    }

    /// <summary>
    /// The strictness the program saves decides the effect of each rule by its own word, although all report one ID.
    /// </summary>
    /// <param name="strictness">The strictness set by the command.</param>
    /// <param name="expected">The level of each name that is reported.</param>
    [Theory]
    [InlineData("quiet", "Total error, run warning")]
    [InlineData("standard", "Total error, run warning, Size warning")]
    [InlineData("strict", "Total error, run error, Size warning")]
    public void StrictnessFollowsTheSeverityOfEachRule(string strictness, string expected)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("strictness");
            var source = Class("private int Total;", "public void run() { }", "public int Size { get; }");
            var rules = Fields("error", "_") + Rule("methods", "warning", "method", "pascal_case") + Rule("properties", "suggestion", "property", "camel_case");

            repository.Write("commitfence.json", PlainSettings);
            repository.Write(ConfigPath, Top + rules);
            repository.Write(OrderPath, source);

            var set = sandbox.RunProgram(repository.Folder, "settings", "set", "strictness", strictness);

            Assert.True(set.ExitCode == 0, Describe("settings", set));

            var levels = new List<string>();

            foreach(var result in Review(sandbox, repository, 1, "--files", OrderPath).Results)
            {
                levels.Add(NameAt(source, result) + " " + result.Level);
            }

            Assert.Equal(expected, string.Join(", ", levels));
        }
    }

    /// <summary>
    /// A name that an interface may ask for is left out while the interface is not found, which the summary says, and the
    /// private name beside it is reported. The folder has the interface, so it reports the public name that is not there for
    /// it and says nothing. An interface that is in no file of the folder leaves the name out there too.
    /// </summary>
    [Fact]
    public void ANameThatAMissingInterfaceMayAskForIsLeftOutWithANote()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("interfaces");
            var source = Class("public void run() { }", "public void stop() { }", "private void hide() { }").Replace("class Order", "class Order : IJob", StringComparison.Ordinal);
            var stop = Place(OrderPath, source, "stop") + " warning: The name 'stop' does not follow the naming rule 'methods': Pascal case.";
            var hide = Place(OrderPath, source, "hide") + " warning: The name 'hide' does not follow the naming rule 'methods': Pascal case.";

            // the interface's own file has the rule off, so that only the class is reported
            repository.WriteProject(PlainSettings);
            repository.Write(ConfigPath, Top + Rule("methods", "warning", "method", "pascal_case") + "[IJob.cs]\ndotnet_naming_rule.methods.severity = none\n");
            repository.Write("src/IJob.cs", "namespace Shop;\n\npublic interface IJob\n{\n    void run();\n}\n");
            repository.Write(OrderPath, source);
            repository.Commit("initial");

            var alone = Review(sandbox, repository, 0, "--files", OrderPath);
            var whole = Review(sandbox, repository, 0, "--all");

            Assert.Equal(new string[] { hide }, Told(alone));
            Assert.Contains(LeftOutNote, alone.Properties.Summary, StringComparison.Ordinal);
            Assert.Equal(new string[] { stop, hide }, Told(whole));
            Assert.DoesNotContain(LeftOutNote, whole.Properties.Summary, StringComparison.Ordinal);

            repository.Git("rm", "-q", "src/IJob.cs");
            repository.Commit("without the interface");

            var missing = Review(sandbox, repository, 0, "--all");

            Assert.Equal(new string[] { hide }, Told(missing));
            Assert.Contains(LeftOutNote, missing.Properties.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The lines of a rule with a group and a style of its own name.
    /// </summary>
    private static string Rule(string name, string severity, string kinds, string capitalization)
    {
        return $"dotnet_naming_rule.{name}.severity = {severity}\ndotnet_naming_rule.{name}.symbols = {name}\ndotnet_naming_rule.{name}.style = {name}\n"
            + $"dotnet_naming_symbols.{name}.applicable_kinds = {kinds}\ndotnet_naming_style.{name}.capitalization = {capitalization}\n";
    }

    private static string Fields(string severity, string prefix)
    {
        return Rule("fields", severity, "field", "camel_case") + "dotnet_naming_style.fields.required_prefix = " + prefix + "\n";
    }

    private static string Class(params string[] members)
    {
        return "namespace Shop;\n\npublic class Order\n{\n    " + string.Join("\n    ", members) + "\n}\n";
    }

    /// <summary>
    /// Runs a review that covers every file it was given and ends with the exit code. Returns its log.
    /// </summary>
    private static SarifRun Review(GitSandbox sandbox, SandboxRepository repository, int exitCode, params string[] scope)
    {
        var arguments = new List<string> { "review" };

        arguments.AddRange(scope);
        arguments.Add("--format");
        arguments.Add("sarif");

        var review = sandbox.RunProgram(repository.Folder, arguments.ToArray());

        Assert.True(review.ExitCode == exitCode, Describe(scope[0], review));

        var log = Assert.IsType<SarifLog>(JsonSerializer.Deserialize(review.Output, SarifJsonContext.Default.SarifLog));
        var run = Assert.Single(log.Runs);

        Assert.Empty(run.Properties.Coverage.Entries);

        return run;
    }

    /// <summary>
    /// Every finding of a log with its place, level and message, by file and line.
    /// </summary>
    private static List<string> Told(SarifRun run)
    {
        var told = new List<string>();

        foreach(var result in run.Results)
        {
            var location = Assert.Single(result.Locations).PhysicalLocation;
            var aside = result.Suppressions == null ? "" : ", set aside, " + Assert.Single(result.Suppressions).Justification;

            Assert.Equal(Id, result.RuleId);
            told.Add(PlaceOf(location.ArtifactLocation.Uri, location.Region.StartLine, location.Region.StartColumn.GetValueOrDefault()) + " " + result.Level + aside + ": " + result.Message.Text);
        }

        told.Sort(string.CompareOrdinal);

        return told;
    }

    /// <summary>
    /// Where the text first holds the name.
    /// </summary>
    private static string Place(string file, string text, string name)
    {
        var before = text.AsSpan(0, text.AsSpan().IndexOf(name, StringComparison.Ordinal));

        return PlaceOf(file, ReviewSources.LineOf(text, name), before.Length - before.LastIndexOf('\n'));
    }

    private static string PlaceOf(string file, int line, int column)
    {
        return file + "(" + line.ToString(CultureInfo.InvariantCulture) + "," + column.ToString(CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>
    /// The name the source has at the place of a finding.
    /// </summary>
    private static string NameAt(string source, SarifResult result)
    {
        var region = Assert.Single(result.Locations).PhysicalLocation.Region;
        var rest = source.AsSpan();

        for(var i = 1; i < region.StartLine; i++)
        {
            rest = rest.Slice(rest.IndexOf('\n') + 1);
        }

        rest = rest.Slice(region.StartColumn.GetValueOrDefault() - 1);

        return rest.Slice(0, rest.IndexOfAny(" (;")).ToString();
    }

    private static string Describe(string what, ProcessResult result)
    {
        return $"{what} ended with {result.ExitCode}:{Environment.NewLine}{result.Output}{result.Error}";
    }
}