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
/// The naming rules of .editorconfig on the Review screen, with the review the program composes on a disposable repository.
/// The rules share one ID, so each finding has to name the rule it breaks and the line that gave that rule its effect.
/// </summary>
public sealed class NamingReviewPageTests
{
    private static string TopPath { get; } = "Top.cs";

    private static string NestedPath { get; } = "src/Nested.cs";

    private static string RootConfigPath { get; } = ".editorconfig";

    private static string NestedConfigPath { get; } = "src/.editorconfig";

    // the methods have their severity on line 2 and the fields theirs on line 7
    private static string RootConfig { get; } = "[*.cs]\n" + Rule("methods", "warning", "method", "pascal_case")
        + Rule("fields", "error", "field", "camel_case") + "dotnet_naming_style.fields.required_prefix = _\n";

    // the nested file says something of the fields alone, on its line 3
    private static string NestedConfig { get; } = "[*.cs]\n\ndotnet_naming_rule.fields.severity = warning\n";

    // what only the disk holds: it moves every line and turns the rules off
    private static string TurnedOff { get; } = "# one\n# two\n[*.cs]\ndotnet_diagnostic.IDE1006.severity = none\n";

    private static string Fine { get; } = "    private int _first;\n    public int Run()\n    {\n        return 1;\n    }\n";

    private static string Broken { get; } = "    private int Second;\n    public int stop()\n    {\n        return 1;\n    }\n";

    private static int ShortCommitLength { get; } = 7;

    /// <summary>
    /// Two files break both rules, and the nested one has another severity for the fields. In a folder review and in one of
    /// the unstaged changes, each finding tells the rule its name breaks, and opens the line that gave that rule its effect.
    /// The command line reports the same.
    /// </summary>
    /// <param name="choice">The choice of the review bar: 2 a folder, 3 the unstaged changes.</param>
    /// <param name="scope">The same scope on the command line.</param>
    [AvaloniaTheory]
    [InlineData(2, "--all")]
    [InlineData(3, "--unstaged")]
    public async Task EachNameOpensTheLineOfTheRuleItBreaks(int choice, string scope)
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository, Fine);
            WriteCode(repository, Fine + Broken);

            var model = await ReviewAsync(repository, choice);

            var expected = new string[]
            {
                "Top.cs(8) error IDE1006: The name 'Second' does not follow the naming rule 'fields': camel case, prefix '_'.",
                "Top.cs(9) warning IDE1006: The name 'stop' does not follow the naming rule 'methods': Pascal case.",
                "src/Nested.cs(8) warning IDE1006: The name 'Second' does not follow the naming rule 'fields': camel case, prefix '_'.",
                "src/Nested.cs(9) warning IDE1006: The name 'stop' does not follow the naming rule 'methods': Pascal case."
            };

            Assert.Equal(expected, DesktopFindings(model));
            Assert.Equal(expected, CommandLineFindings(repository, scope));
            Assert.Equal(new string[] { ".editorconfig:7", ".editorconfig:2", "src/.editorconfig:3", ".editorconfig:2" }, OpenedSettings(model, repository));
        }
    }

    /// <summary>
    /// A change edits the body of one method with a bad name and renames another. Staged, and then committed for a push, it
    /// is reported for the new name alone, by the rules git holds: on disk they are turned off by then. The finding names
    /// that version of the file, and opens nothing on disk.
    /// </summary>
    [AvaloniaFact]
    public async Task AStagedAndAPushedNameAreJudgedByTheRulesGitHolds()
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository, Broken + Method("halt"));
            repository.Git("init", "-q", "--bare", "../remote.git");
            repository.Git("remote", "add", "origin", "../remote.git");
            repository.Git("push", "-q", "-u", "origin", "main");
            repository.Write(TopPath, Class("Top", Broken.Replace("return 1", "return 2", StringComparison.Ordinal) + Method("pause")));
            repository.Git("add", "-A");
            repository.Write(RootConfigPath, TurnedOff);

            var expected = new string[] { "Top.cs(8) warning IDE1006: The name 'pause' does not follow the naming rule 'methods': Pascal case." };
            var staged = await ReviewAsync(repository, 1);

            Assert.Equal(expected, DesktopFindings(staged));
            Assert.Equal(expected, CommandLineFindings(repository, "--staged"));
            AssertOpensNothing(staged, "in the staged copy");

            repository.Git("commit", "-q", "-m", "a new name");

            var head = repository.Git("rev-parse", "HEAD").AsSpan(0, ShortCommitLength).ToString();
            var pushed = await ReviewAsync(repository, 0);

            Assert.Equal(expected, DesktopFindings(pushed));
            Assert.Equal(expected, CommandLineFindings(repository, "--push"));
            AssertOpensNothing(pushed, "in commit " + head);
        }
    }

    /// <summary>
    /// The lines of a rule with a group and a style of its own name. The first gives its severity.
    /// </summary>
    private static string Rule(string name, string severity, string kinds, string capitalization)
    {
        return $"dotnet_naming_rule.{name}.severity = {severity}\ndotnet_naming_rule.{name}.symbols = {name}\ndotnet_naming_rule.{name}.style = {name}\n"
            + $"dotnet_naming_symbols.{name}.applicable_kinds = {kinds}\ndotnet_naming_style.{name}.capitalization = {capitalization}\n";
    }

    private static string Class(string name, string members)
    {
        return "public class " + name + "\n{\n" + members + "}\n";
    }

    private static string Method(string name)
    {
        return "    public int " + name + "()\n    {\n        return 1;\n    }\n";
    }

    private static void CommitBaseline(SandboxedRepository repository, string members)
    {
        repository.Write("commitfence.json", /*lang=json,strict*/ """{ "rules": [] }""");
        repository.Write(RootConfigPath, RootConfig);
        repository.Write(NestedConfigPath, NestedConfig);
        WriteCode(repository, members);
        repository.Git("add", "-A");
        repository.Git("commit", "-q", "-m", "baseline");
    }

    private static void WriteCode(SandboxedRepository repository, string members)
    {
        repository.Write(TopPath, Class("Top", members));
        repository.Write(NestedPath, Class("Nested", members));
    }

    /// <summary>
    /// Every finding the screen lists, by file and line.
    /// </summary>
    private static List<string> DesktopFindings(ReviewViewModel model)
    {
        var found = new List<string>();

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                Assert.Equal("Naming rule violation", finding.Title);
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

    /// <summary>
    /// The one finding names the methods' line of the version under review, which is no line of the file on disk.
    /// </summary>
    private static void AssertOpensNothing(ReviewViewModel model, string version)
    {
        var finding = Assert.Single(Assert.Single(model.FileGroups).Findings);

        Assert.StartsWith("From .editorconfig " + version + ", set for *.cs on line 2", finding.SourceLine, StringComparison.Ordinal);
        Assert.False(finding.OpenLineCommand.CanExecute(null));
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