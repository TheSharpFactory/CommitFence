using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Cli.Console;
using CF.Composition;
using CF.Core.Code;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The preferences for "var" of .editorconfig on the Review screen, with the review the program composes on a disposable
/// repository. Three preferences share two IDs, so each finding has to open the line that gave its own preference its effect.
/// </summary>
public sealed class VariableStyleReviewTests
{
    private static string TopPath { get; } = "Top.cs";

    private static string NestedPath { get; } = "src/Nested.cs";

    private static string RootConfigPath { get; } = ".editorconfig";

    private static string PlainSettings { get; } = /*lang=json,strict*/ """{ "rules": [] }""";

    // line 5 gives the built-in types their severity; the two preferences for "var" give their own, on lines 3 and 4
    private static string RootConfig { get; } = "[*.cs]\ncsharp_style_var_for_built_in_types = false\ncsharp_style_var_when_type_is_apparent = true:error\n"
        + "csharp_style_var_elsewhere = true:warning\ndotnet_diagnostic.IDE0008.severity = warning\n";

    // the nested file says something of one preference alone, on its line 3
    private static string NestedConfig { get; } = "[*.cs]\n\ncsharp_style_var_elsewhere = true:error\n";

    // what only the disk holds: it moves every line and turns the checks off
    private static string TurnedOff { get; } = "# one\n# two\n[*.cs]\ndotnet_diagnostic.IDE0007.severity = none\ndotnet_diagnostic.IDE0008.severity = none\n";

    private static string Fine { get; } = "        int first = 1;\n";

    /// <summary>
    /// Two files break the three preferences, and the nested one has another severity for the third. In a folder review and
    /// in one of the unstaged changes, each finding opens the line that gave its preference its effect, also where two of
    /// them share an ID. The command line reports the same.
    /// </summary>
    /// <param name="choice">The choice of the review bar: 2 a folder, 3 the unstaged changes.</param>
    /// <param name="scope">The same scope on the command line.</param>
    [AvaloniaTheory]
    [InlineData(2, "--all")]
    [InlineData(3, "--unstaged")]
    public async Task EachVariableOpensTheLineOfItsOwnPreference(int choice, string scope)
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository, Fine);
            repository.Write(TopPath, Class("Top", Fine + Broken("Top")));
            repository.Write(NestedPath, Class("Nested", Fine + Broken("Nested")));

            var model = await ReviewAsync(repository, choice);

            var expected = new string[]
            {
                "Top.cs(6) warning IDE0008: Use an explicit type instead of var.",
                "Top.cs(7) error IDE0007: Use var instead of an explicit type.",
                "Top.cs(8) warning IDE0007: Use var instead of an explicit type.",
                "src/Nested.cs(6) warning IDE0008: Use an explicit type instead of var.",
                "src/Nested.cs(7) error IDE0007: Use var instead of an explicit type.",
                "src/Nested.cs(8) error IDE0007: Use var instead of an explicit type."
            };

            Assert.Equal(expected, DesktopFindings(model));
            Assert.Equal(expected, CommandLineFindings(repository, scope));
            Assert.Equal(
                new string[] { ".editorconfig:5", ".editorconfig:3", ".editorconfig:4", ".editorconfig:5", ".editorconfig:3", "src/.editorconfig:3" },
                OpenedSettings(model, repository));
        }
    }

    /// <summary>
    /// A staged variable is judged by the staged preferences, although they are turned off on disk by then and the variable
    /// is written as asked there. The finding names the staged copy and opens nothing on disk.
    /// </summary>
    [AvaloniaFact]
    public async Task AStagedVariableIsJudgedByTheStagedPreferences()
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository, Fine);
            repository.Write(TopPath, Class("Top", Fine + "        Top made = new Top();\n"));
            repository.Git("add", "-A");
            repository.Write(TopPath, Class("Top", Fine + "        var made = new Top();\n"));
            repository.Write(RootConfigPath, TurnedOff);

            var expected = new string[] { "Top.cs(6) error IDE0007: Use var instead of an explicit type." };
            var model = await ReviewAsync(repository, 1);

            Assert.Equal(expected, DesktopFindings(model));
            Assert.Equal(expected, CommandLineFindings(repository, "--staged"));

            var finding = Assert.Single(Assert.Single(model.FileGroups).Findings);

            Assert.StartsWith("From .editorconfig in the staged copy, set for *.cs on line 3", finding.SourceLine, StringComparison.Ordinal);
            Assert.False(finding.OpenLineCommand.CanExecute(null));
        }
    }

    /// <summary>
    /// A folder review reads the files together, so it reports the variables that rest on another file, and it leaves out
    /// the folder the settings exclude.
    /// </summary>
    [AvaloniaFact]
    public async Task AFolderReviewReadsTheOtherFilesAndLeavesOutTheExcludedFolder()
    {
        using(var repository = new SandboxedRepository())
        {
            var calls = "        var count = Factory.Count();\n        Top made = Factory.Create();\n";

            CommitBaseline(repository, Fine);
            repository.Write("src/Factory.cs", "public static class Factory\n{\n    public static int Count() { return 1; }\n    public static Top Create() { return new Top(); }\n}\n");
            repository.Write(TopPath, Class("Top", calls));
            repository.Write("src/Made/Left.cs", Class("Left", calls));

            var excluded = repository.RunCommandLine("settings", "exclude-folder", "**/Made");

            Assert.True(excluded.ExitCode == 0, excluded.Output + excluded.Error);
            repository.Git("add", "-A");
            repository.Git("commit", "-q", "-m", "a factory");

            var expected = new string[]
            {
                "Top.cs(5) warning IDE0008: Use an explicit type instead of var.",
                "Top.cs(6) warning IDE0007: Use var instead of an explicit type."
            };

            Assert.Equal(expected, DesktopFindings(await ReviewAsync(repository, 2)));
            Assert.Equal(expected, CommandLineFindings(repository, "--all"));
        }
    }

    /// <summary>
    /// A class with the statements in the body of a method, from line 5.
    /// </summary>
    private static string Class(string name, string statements)
    {
        return "public class " + name + "\n{\n    public void Run()\n    {\n" + statements + "    }\n\n    public " + name + " Copy() { return this; }\n}\n";
    }

    /// <summary>
    /// One variable for each of the three preferences, none as it asks.
    /// </summary>
    private static string Broken(string name)
    {
        return $"        var count = 1;\n        {name} made = new {name}();\n        {name} copy = made.Copy();\n";
    }

    private static void CommitBaseline(SandboxedRepository repository, string statements)
    {
        repository.Write("commitfence.json", PlainSettings);
        repository.Write(RootConfigPath, RootConfig);
        repository.Write("src/.editorconfig", NestedConfig);
        repository.Write(TopPath, Class("Top", statements));
        repository.Write(NestedPath, Class("Nested", statements));
        repository.Git("add", "-A");
        repository.Git("commit", "-q", "-m", "baseline");
    }

    /// <summary>
    /// Every finding the screen lists, by file and line. Its title is the one of its ID.
    /// </summary>
    private static List<string> DesktopFindings(ReviewViewModel model)
    {
        var found = new List<string>();

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                var wantsVar = string.CompareOrdinal(finding.RuleId, "IDE0007") == 0;

                Assert.Equal(wantsVar ? "Use var instead of an explicit type" : "Use an explicit type instead of var", finding.Title);
                found.Add(Told(group.Path, finding.Line.Value, finding.IsBlock ? "error" : "warning", finding.RuleId + ": " + finding.Message));
            }
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    /// <summary>
    /// Every finding the command line reports for a scope, as the screen's are told.
    /// </summary>
    private static List<string> CommandLineFindings(SandboxedRepository repository, string scope)
    {
        var command = repository.RunCommandLine("review", scope, "--format", "sarif", "--output", repository.ReportPath);

        Assert.True(command.ExitCode == 0 || command.ExitCode == 1, command.Output + command.Error);

        var log = Assert.IsType<SarifLog>(JsonSerializer.Deserialize(File.ReadAllText(repository.ReportPath), SarifJsonContext.Default.SarifLog));
        var found = new List<string>();

        foreach(var result in Assert.Single(log.Runs).Results)
        {
            var place = Assert.Single(result.Locations).PhysicalLocation;

            found.Add(Told(place.ArtifactLocation.Uri, place.Region.StartLine, result.Level, result.RuleId + ": " + result.Message.Text));
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    private static string Told(string path, int line, string level, string message)
    {
        return $"{path}({line}) {level} {message}";
    }

    /// <summary>
    /// The file and line each finding opens, in the order the findings are told. The finding names the same line in words.
    /// </summary>
    private static IEnumerable<string> OpenedSettings(ReviewViewModel model, SandboxedRepository repository)
    {
        // by the folder git names: the temporary folder may be reached through a link, which git resolves
        var root = repository.Git("rev-parse", "--show-toplevel").TrimEnd('\r', '\n');
        var opened = new OpenLineRequests();
        var settings = new SortedDictionary<string, string>(StringComparer.Ordinal);

        model.OpenLineRequested += opened.OnOpenLineRequested;

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                finding.OpenLineCommand.Execute(null);

                var file = Path.GetRelativePath(root, opened.Last.Path).Replace('\\', '/');

                Assert.StartsWith("From " + file + ", set for *.cs on line " + opened.Last.Line + ",", finding.SourceLine, StringComparison.Ordinal);
                settings.Add(group.Path + "(" + finding.Line.Value + ")", file + ":" + opened.Last.Line);
            }
        }

        return settings.Values;
    }

    private static async Task<ReviewViewModel> ReviewAsync(SandboxedRepository repository, int choice)
    {
        var shownRules = new List<string>();
        var model = new ReviewViewModel(new ReviewParts
        {
            Review = Compose(repository),
            Clock = new SystemClock(),
            Folder = Samples.Folder(repository.Folder),
            ShowRule = shownRules.Add,
            Errors = Samples.ErrorsOrNone(null)
        });

        model.SelectedChoice = model.Choices[choice];
        await model.RunCommand.ExecuteAsync(null);

        Assert.True(model.HasResult, "the desktop shows no result: " + model.BannerText);

        return model;
    }

    /// <summary>
    /// The review service as the composition root builds it, with git and the language started in the repository's environment.
    /// </summary>
    private static IReviewService Compose(SandboxedRepository repository)
    {
        var runner = repository.Runner;
        var fileSystem = new SystemFileSystem();
        var git = new GitCommandLine(runner);
        var dataFolder = new FixedDataFolder(repository.DataFolder);
        var languages = new List<ILanguage> { new CSharpLanguage(runner, fileSystem) };

        return CompositionRoot.CreateReviewService(new ReviewServiceRequest
        {
            Parts = new CompositionParts
            {
                FileSystem = fileSystem,
                Clock = new SystemClock(),
                ProcessRunner = runner,
                DataFolder = dataFolder,
                Git = git,
                ProductInfo = new ProductInfoService()
            },
            Languages = languages,
            Analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() },
            SettingsFile = new SettingsFile(fileSystem, new SettingsReader(languages)),
            History = new FileReviewHistory(dataFolder),
            Status = git,
            UnstagedChanges = new UnstagedGitChanges(runner)
        });
    }
}