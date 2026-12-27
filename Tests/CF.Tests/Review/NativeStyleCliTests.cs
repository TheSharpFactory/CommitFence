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
/// The style checks as a user runs them: the program built from these sources, started as its own process on a disposable
/// repository, and what its SARIF log says of each finding.
/// </summary>
public sealed class NativeStyleCliTests
{
    private static string OrderPath { get; } = "src/Order.cs";

    private static string MadePath { get; } = "src/Made/Order.cs";

    private static string Preference { get; } = "root = true\n[*.cs]\ncsharp_preferred_modifier_order = public,private,static,readonly:";

    // the class breaks the order from the first commit; each change adds one field that does and one that does not
    private static string Head { get; } = "namespace Shop;\n\nstatic public class Order\n{\n";

    private static string Committed { get; } = Head + "    public static int First;\n}\n";

    private static string Staged { get; } = Head + "    public static int First;\n    static public int Second;\n    public static int Third;\n}\n";

    private static string Working { get; } = Head + "    public static int First;\n    public static int Second;\n    public static int Third;\n    static public int Fourth;\n}\n";

    private static string PricesPath { get; } = "src/Prices.cs";

    private static string CompactPath { get; } = "src/Compact/Prices.cs";

    private static string SiblingPath { get; } = "src/Sibling.cs";

    private static string CompactConfigPath { get; } = "src/Compact/.editorconfig";

    private static string Braces { get; } = "root = true\n[*.cs]\ncsharp_style_expression_bodied_methods = false:";

    private static string Arrows { get; } = "[*.cs]\ncsharp_style_expression_bodied_methods = true:";

    /// <summary>
    /// One file is staged and then edited again, and so is its .editorconfig: the staged review blocks on the field and with
    /// the severity git holds, the unstaged review warns of the field on disk with the severity on disk, and neither
    /// reports the class, which no change touched.
    /// </summary>
    [Fact]
    public void APartlyStagedFileIsJudgedByTheSettingsOfTheVersionUnderReview()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("partly-staged");

            repository.Write("commitfence.json", ReviewSources.Settings());
            repository.Write(".editorconfig", Preference + "suggestion\n");
            repository.Write(OrderPath, Committed);
            repository.Commit("initial");
            repository.Write(".editorconfig", Preference + "error\n");
            repository.Write(OrderPath, Staged);
            repository.Git("add", "-A");
            repository.Write(".editorconfig", Preference + "warning\n");
            repository.Write(OrderPath, Working);

            Assert.Equal(new string[] { Place(OrderPath, Staged, "static public int Second", "error IDE0036") }, Review(sandbox, repository, 1, "--staged"));
            Assert.Equal(new string[] { Place(OrderPath, Working, "static public int Fourth", "warning IDE0036") }, Review(sandbox, repository, 0, "--unstaged"));
        }
    }

    /// <summary>
    /// Every change adds a method with an arrow and one with braces, in two folders that ask for opposite forms: each
    /// folder reports the one its nearest file does not want, in the text and with the severity of the version under
    /// review. The methods next to the change and the file beside it break the preference too, and are not reported. Of two
    /// such methods, a new name leaves the body alone, while a comment after the closing brace has the return reported.
    /// </summary>
    [Fact]
    public void EachFolderAsksForItsOwnBodiesInTheVersionUnderReview()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("bodies");
            var committed = Prices(Methods(1));
            var staged = Prices(Methods(1) + Methods(2));
            var working = Prices(Methods(1) + Methods(3) + Methods(2));

            repository.WriteProject(ReviewSources.Settings());
            repository.Write(SiblingPath, committed);
            WriteBodies(repository, committed, "suggestion", "suggestion");
            repository.Commit("initial");
            WriteBodies(repository, staged, "error", "warning");
            repository.Git("add", "-A");
            WriteBodies(repository, working, "warning", "error");

            Assert.Equal(
                new string[] { Place(CompactPath, staged, "return 2;", "warning IDE0022"), Place(PricesPath, staged, "=> 2", "error IDE0022") },
                Review(sandbox, repository, 1, "--staged"));

            Assert.Equal(
                new string[] { Place(CompactPath, working, "return 3;", "error IDE0022"), Place(PricesPath, working, "=> 3", "warning IDE0022") },
                Review(sandbox, repository, 1, "--unstaged"));

            Assert.Equal(new string[] { Place(SiblingPath, committed, "=> 1", "warning IDE0022") }, Review(sandbox, repository, 0, "--files", SiblingPath));

            repository.Commit("bodies");

            var renamed = working.Replace("Braces1()", "Renamed()", StringComparison.Ordinal);
            var touched = renamed.Replace("return 2;\n    }", "return 2;\n    } // end", StringComparison.Ordinal);

            repository.Write(CompactPath, touched);

            Assert.Equal(new string[] { Place(CompactPath, touched, "return 2;", "error IDE0022") }, Review(sandbox, repository, 1, "--unstaged"));
        }
    }

    /// <summary>
    /// A folder the settings leave out is left out of the review of the whole repository, of named files and of a staged
    /// change, by command and from the hook: the same breach in the file beside it is reported each time.
    /// </summary>
    [Fact]
    public void AFolderLeftOutIsNotJudgedWhenItsFileIsNamedOrStaged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out");
            var committed = new string[] { Place(OrderPath, Committed, "static public class", "warning IDE0036") };
            var staged = new string[] { Place(OrderPath, Staged, "static public int Second", "warning IDE0036") };

            repository.Write("commitfence.json", /*lang=json,strict*/ "{ \"excludeFolders\": [\"**/Made\"], \"rules\": [] }\n");
            repository.Write(".editorconfig", Preference + "warning\n");
            repository.Write(OrderPath, Committed);
            repository.Write(MadePath, Committed);
            repository.Commit("initial");

            Assert.Equal(committed, Review(sandbox, repository, 0, "--all"));
            Assert.Equal(committed, Review(sandbox, repository, 0, "--files", MadePath, OrderPath));
            Assert.Empty(Review(sandbox, repository, 0, "--files", MadePath));

            repository.Write(MadePath, Staged);
            repository.Git("add", MadePath);

            Assert.Empty(Review(sandbox, repository, 0, "--staged"));

            repository.Write(OrderPath, Staged);
            repository.Git("add", OrderPath);

            Assert.Equal(staged, Review(sandbox, repository, 0, "--staged"));
            Assert.Equal(staged, Review(sandbox, repository, 0, "--hook", "pre-commit"));
        }
    }

    private static void WriteBodies(SandboxRepository repository, string text, string braces, string arrows)
    {
        repository.Write(".editorconfig", Braces + braces + "\n");
        repository.Write(CompactConfigPath, Arrows + arrows + "\n");
        repository.Write(PricesPath, text);
        repository.Write(CompactPath, text);
    }

    private static string Prices(string methods)
    {
        return "namespace Shop;\n\npublic class Prices\n{" + methods + "}\n";
    }

    private static string Methods(int number)
    {
        return $"\n    public int Arrow{number}() => {number};\n\n    public int Braces{number}()\n    {{\n        return {number};\n    }}\n";
    }

    /// <summary>
    /// Runs a review that covers every file it was given and ends with the exit code. Returns what it reports.
    /// </summary>
    private static List<string> Review(GitSandbox sandbox, SandboxRepository repository, int exitCode, params string[] scope)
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

        return PlacesOf(run);
    }

    private static List<string> PlacesOf(SarifRun run)
    {
        var places = new List<string>();

        foreach(var result in run.Results)
        {
            var location = Assert.Single(result.Locations).PhysicalLocation;
            var column = location.Region.StartColumn.GetValueOrDefault().ToString(CultureInfo.InvariantCulture);

            places.Add(location.ArtifactLocation.Uri + "(" + location.Region.StartLine + "," + column + "): " + result.Level + " " + result.RuleId);
        }

        places.Sort(string.CompareOrdinal);

        return places;
    }

    /// <summary>
    /// The finding on the line that holds the marker, at the marker's first character.
    /// </summary>
    private static string Place(string file, string text, string marker, string finding)
    {
        var before = text.AsSpan(0, text.AsSpan().IndexOf(marker, StringComparison.Ordinal));
        var column = before.Length - before.LastIndexOf('\n');

        return file + "(" + ReviewSources.LineOf(text, marker) + "," + column + "): " + finding;
    }

    private static string Describe(string what, ProcessResult result)
    {
        return $"{what} ended with {result.ExitCode}:{Environment.NewLine}{result.Output}{result.Error}";
    }
}