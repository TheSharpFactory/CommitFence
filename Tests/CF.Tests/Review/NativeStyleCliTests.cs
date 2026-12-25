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

            Assert.Equal(new string[] { Place(OrderPath, Staged, "static public int Second", "error") }, Review(sandbox, repository, 1, "--staged"));
            Assert.Equal(new string[] { Place(OrderPath, Working, "static public int Fourth", "warning") }, Review(sandbox, repository, 0, "--unstaged"));
        }
    }

    /// <summary>
    /// A folder the settings leave out is left out of the review of the whole repository only: a file in it is still judged
    /// when it is named, and in the lines a staged change touches.
    /// </summary>
    [Fact]
    public void AFolderLeftOutIsStillJudgedWhenItsFileIsNamedOrStaged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out");
            var made = Place(MadePath, Committed, "static public class", "warning");

            repository.Write("commitfence.json", /*lang=json,strict*/ "{ \"excludeFolders\": [\"**/Made\"], \"rules\": [] }\n");
            repository.Write(".editorconfig", Preference + "warning\n");
            repository.Write(OrderPath, Committed);
            repository.Write(MadePath, Committed);
            repository.Commit("initial");

            Assert.Equal(new string[] { Place(OrderPath, Committed, "static public class", "warning") }, Review(sandbox, repository, 0, "--all"));
            Assert.Equal(new string[] { made }, Review(sandbox, repository, 0, "--files", MadePath));

            repository.Write(MadePath, Staged);
            repository.Git("add", MadePath);

            Assert.Equal(new string[] { Place(MadePath, Staged, "static public int Second", "warning") }, Review(sandbox, repository, 0, "--staged"));
        }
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
    private static string Place(string file, string text, string marker, string level)
    {
        var before = text.AsSpan(0, text.AsSpan().IndexOf(marker, StringComparison.Ordinal));
        var column = before.Length - before.LastIndexOf('\n');

        return file + "(" + ReviewSources.LineOf(text, marker) + "," + column + "): " + level + " IDE0036";
    }

    private static string Describe(string what, ProcessResult result)
    {
        return $"{what} ended with {result.ExitCode}:{Environment.NewLine}{result.Output}{result.Error}";
    }
}