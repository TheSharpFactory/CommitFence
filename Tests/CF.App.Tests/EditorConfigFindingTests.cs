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
/// Findings of a style check that names the .editorconfig line it was judged by: the Review screen runs the review the program
/// composes on a disposable repository with two .editorconfig files, and each finding names, and opens, its own.
/// </summary>
public sealed class EditorConfigFindingTests
{
    private static string TopPath { get; } = "Top.cs";

    private static string NestedPath { get; } = "src/Nested.cs";

    private static string RootConfigPath { get; } = ".editorconfig";

    private static string NestedConfigPath { get; } = "src/.editorconfig";

    // the check is turned on as a warning on line 2 of the root's file
    private static string RootConfig { get; } = "[*.cs]\ndotnet_style_allow_multiple_blank_lines_experimental = false:warning\n";

    // the nested file makes it an error on its line 3
    private static string NestedConfig { get; } = "[*.cs]\n\ndotnet_diagnostic.IDE2000.severity = error\n";

    // what only the disk holds: it moves every line, and says nothing of the version git holds
    private static string Unrelated { get; } = "# one\n# two\n# three\n# four\n";

    private static string ProjectFile { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n";

    private static int ShortCommitLength { get; } = 7;

    /// <summary>
    /// A folder review and a review of the unstaged changes read the working folder: each finding names the file, the pattern
    /// and the line that gave its effect, and its button opens exactly that line. The rule page, which knows a rule by its id
    /// only, is not offered.
    /// </summary>
    /// <param name="choice">The choice of the review bar: 2 a folder, 3 the unstaged changes.</param>
    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task AWorkingFolderReviewOpensTheLineThatGaveEachFindingItsEffect(int choice)
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository);
            WriteChanges(repository);
            var shownRules = new List<string>();
            var model = await ReviewAsync(repository, choice, shownRules);
            var top = FindingIn(model, TopPath);
            var nested = FindingIn(model, NestedPath);

            Assert.False(top.IsBlock);
            Assert.True(nested.IsBlock);
            Assert.StartsWith("From .editorconfig, set for *.cs on line 2,", top.SourceLine, StringComparison.Ordinal);
            Assert.StartsWith("From src/.editorconfig, set for *.cs on line 3,", nested.SourceLine, StringComparison.Ordinal);
            Assert.Equal("Open .editorconfig at line 2", top.OpenLineText);
            Assert.Equal("Open .editorconfig at line 3", nested.OpenLineText);

            // by the folder git names: the temporary folder may be reached through a link, which git resolves
            var root = repository.Git("rev-parse", "--show-toplevel").TrimEnd('\r', '\n');
            var opened = new OpenLineRequests();

            model.OpenLineRequested += opened.OnOpenLineRequested;
            AssertOpens(top, opened, new OpenLineRequest(Path.GetFullPath(Path.Combine(root, ".editorconfig")), 2));
            AssertOpens(nested, opened, new OpenLineRequest(Path.GetFullPath(Path.Combine(root, "src", ".editorconfig")), 3));
            AssertNoRulePage(nested, shownRules);

            var clipboard = new FakeClipboard();

            model.Clipboard = clipboard;
            await top.Copy.CopyCommand.ExecuteAsync(null);
            var topPrompt = clipboard.Text;

            await nested.Copy.CopyCommand.ExecuteAsync(null);
            var nestedPrompt = clipboard.Text;

            Assert.Contains(TopPath, topPrompt, StringComparison.Ordinal);
            Assert.DoesNotContain(NestedPath, topPrompt, StringComparison.Ordinal);
            Assert.Contains("It only warns", topPrompt, StringComparison.Ordinal);
            Assert.Contains(NestedPath, nestedPrompt, StringComparison.Ordinal);
            Assert.DoesNotContain(TopPath, nestedPrompt, StringComparison.Ordinal);
            Assert.Contains("It blocks", nestedPrompt, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A review of the staged changes reads the settings the index holds, and says so. The lines it names are not lines of the
    /// files on disk, so nothing opens them.
    /// </summary>
    [AvaloniaFact]
    public async Task AStagedReviewNamesTheStagedCopyAndOpensNoFile()
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository);
            WriteChanges(repository);
            repository.Git("add", "-A");
            WriteUnrelatedSettings(repository);
            var shownRules = new List<string>();

            var model = await ReviewAsync(repository, 1, shownRules);

            AssertOpensNothing(model, "in the staged copy", shownRules);
        }
    }

    /// <summary>
    /// A review of a push reads the settings the pushed commit holds, and names that commit. Nothing opens a file on disk.
    /// </summary>
    [AvaloniaFact]
    public async Task APushReviewNamesTheCommitAndOpensNoFile()
    {
        using(var repository = new SandboxedRepository())
        {
            CommitBaseline(repository);
            repository.Git("init", "-q", "--bare", "../remote.git");
            repository.Git("remote", "add", "origin", "../remote.git");
            repository.Git("push", "-q", "-u", "origin", "main");
            WriteChanges(repository);
            repository.Git("commit", "-q", "-a", "-m", "two gaps");
            var head = repository.Git("rev-parse", "HEAD").AsSpan(0, ShortCommitLength).ToString();

            WriteUnrelatedSettings(repository);
            var shownRules = new List<string>();

            var model = await ReviewAsync(repository, 0, shownRules);

            AssertOpensNothing(model, "in commit " + head, shownRules);
        }
    }

    /// <summary>
    /// The checks of namespaces, using directives and modifiers: the desktop's folder review and the command line's review
    /// of the whole repository report the same findings, and each finding on the desktop opens the line that gave its
    /// effect. The nested file asks for the other form of namespace, sets a severity alone for the modifiers and leaves the
    /// using directives to the root's file.
    /// </summary>
    [AvaloniaFact]
    public async Task TheDesktopAndTheCommandLineAgreeAndEachFindingOpensItsOwnSetting()
    {
        using(var repository = new SandboxedRepository())
        {
            repository.Write("commitfence.json", /*lang=json,strict*/ """{ "rules": [] }""");
            repository.Write("App.csproj", ProjectFile);
            repository.Write(RootConfigPath, "[*.cs]\ncsharp_style_namespace_declarations = file_scoped:warning\n"
                + "csharp_using_directive_placement = outside_namespace:warning\ncsharp_preferred_modifier_order = public,static:warning\n");
            repository.Write(NestedConfigPath, "[*.cs]\ndotnet_diagnostic.IDE0036.severity = error\ncsharp_style_namespace_declarations = block_scoped:error\n");
            repository.Write(TopPath, "namespace Shop\n{\n    using System;\n\n    static public class Top\n    {\n    }\n}\n");
            repository.Write(NestedPath, "namespace Shop;\n\nusing System;\n\nstatic public class Nested\n{\n}\n");
            repository.Git("add", "-A");
            repository.Git("commit", "-q", "-m", "baseline");
            var shownRules = new List<string>();

            var model = await ReviewAsync(repository, 2, shownRules);
            var command = repository.RunCommandLine("review", "--all", "--format", "sarif", "--output", repository.ReportPath);

            var expected = new string[]
            {
                "Top.cs(1): IDE0161 warning",
                "Top.cs(3): IDE0065 warning",
                "Top.cs(5): IDE0036 warning",
                "src/Nested.cs(1): IDE0160 error",
                "src/Nested.cs(3): IDE0065 warning",
                "src/Nested.cs(5): IDE0036 error"
            };

            Assert.True(command.ExitCode == 1, command.Output + command.Error);
            Assert.Equal(expected, CommandLineFindings(repository.ReportPath));

            var settings = new string[] { ".editorconfig:2", ".editorconfig:3", ".editorconfig:4", "src/.editorconfig:3", ".editorconfig:3", "src/.editorconfig:2" };

            AssertDesktopFindings(model, repository, expected, settings);
        }
    }

    /// <summary>
    /// The checks of bodies on files that are staged and then edited again, as are both .editorconfig files: for the staged
    /// and for the unstaged changes the desktop and the command line report the same bodies, and the desktop names the line
    /// that set each in the version under review. The two kinds of operator share a preference and not a severity. The
    /// nested file wants its getter as the property's own arrow when staged, and in braces on disk.
    /// </summary>
    [AvaloniaFact]
    public async Task TheDesktopAndTheCommandLineAgreeOnTheBodiesOfAPartlyStagedFile()
    {
        using(var repository = new SandboxedRepository())
        {
            repository.Write("commitfence.json", /*lang=json,strict*/ """{ "rules": [] }""");
            repository.Write("App.csproj", ProjectFile);
            WriteBodies(repository, Operators("byte"), Getter("First"));
            WriteBodySettings(repository, OperatorSettings("suggestion", "suggestion"), PropertySettings("true:suggestion"));
            repository.Git("add", "-A");
            repository.Git("commit", "-q", "-m", "baseline");
            WriteBodies(repository, Operators("byte") + Operators("int"), Getter("First") + Getter("Second"));
            WriteBodySettings(repository, OperatorSettings("warning", "error"), PropertySettings("true:error"));
            repository.Git("add", "-A");
            WriteBodies(repository, Operators("byte") + Operators("long") + Operators("int"), Getter("First") + Getter("Third") + Getter("Second"), "// moved\n");
            WriteBodySettings(repository, Unrelated + OperatorSettings("error", "warning"), Unrelated + PropertySettings("false:error"));

            await AssertBothReportAsync(repository, 1, "--staged", new string[]
            {
                "Top.cs(5): IDE0023 warning. From .editorconfig in the staged copy, set for *.cs on line 2",
                "Top.cs(6): IDE0024 error. From .editorconfig in the staged copy, set for *.cs on line 3",
                "src/Nested.cs(4): IDE0025 error. From src/.editorconfig in the staged copy, set for *.cs on line 2"
            });

            await AssertBothReportAsync(repository, 3, "--unstaged", new string[]
            {
                "Top.cs(6): IDE0023 error. From .editorconfig, set for *.cs on line 6",
                "Top.cs(7): IDE0024 warning. From .editorconfig, set for *.cs on line 7",
                "src/Nested.cs(5): IDE0027 warning. From src/.editorconfig, set for *.cs on line 7"
            });
        }
    }

    /// <summary>
    /// The desktop lists the findings expected, and each names, and opens, the setting at its place in the other list.
    /// </summary>
    private static void AssertDesktopFindings(ReviewViewModel model, SandboxedRepository repository, string[] expected, string[] settings)
    {
        // by the folder git names: the temporary folder may be reached through a link, which git resolves
        var root = repository.Git("rev-parse", "--show-toplevel").TrimEnd('\r', '\n');
        var opened = new OpenLineRequests();
        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);

        model.OpenLineRequested += opened.OnOpenLineRequested;

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                finding.OpenLineCommand.Execute(null);

                var file = Path.GetRelativePath(root, opened.Last.Path).Replace('\\', '/');

                Assert.StartsWith("From " + file + ", set for *.cs on line " + opened.Last.Line + ",", finding.SourceLine, StringComparison.Ordinal);
                found.Add(Place(group.Path, finding.Line.Value, finding.RuleId, finding.IsBlock ? "error" : "warning"), file + ":" + opened.Last.Line);
            }
        }

        Assert.Equal(expected, found.Keys);
        Assert.Equal(settings, found.Values);
    }

    /// <summary>
    /// The desktop reports the places, each with the line that set it, and the command line reports the same places.
    /// </summary>
    /// <param name="repository">The repository under review.</param>
    /// <param name="choice">The choice of the review bar.</param>
    /// <param name="scope">The same scope on the command line.</param>
    /// <param name="expected">Each place, a full stop and the start of the line that tells its setting.</param>
    private static async Task AssertBothReportAsync(SandboxedRepository repository, int choice, string scope, string[] expected)
    {
        var model = await ReviewAsync(repository, choice, new List<string>());
        var command = repository.RunCommandLine("review", scope, "--format", "sarif", "--output", repository.ReportPath);
        var places = new List<string>();
        var told = new List<string>();

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                var place = Place(group.Path, finding.Line.Value, finding.RuleId, finding.IsBlock ? "error" : "warning");
                var origin = finding.SourceLine.AsSpan(0, finding.SourceLine.AsSpan().IndexOf(", where", StringComparison.Ordinal));

                places.Add(place);
                told.Add(place + ". " + origin.ToString());
            }
        }

        places.Sort(string.CompareOrdinal);
        told.Sort(string.CompareOrdinal);

        Assert.Equal(expected, told);
        Assert.True(command.ExitCode == 1, command.Output + command.Error);
        Assert.Equal(places, CommandLineFindings(repository.ReportPath));
    }

    private static List<string> CommandLineFindings(string reportPath)
    {
        var log = Assert.IsType<SarifLog>(JsonSerializer.Deserialize(File.ReadAllText(reportPath), SarifJsonContext.Default.SarifLog));
        var found = new List<string>();

        foreach(var result in Assert.Single(log.Runs).Results)
        {
            var place = Assert.Single(result.Locations).PhysicalLocation;

            found.Add(Place(place.ArtifactLocation.Uri, place.Region.StartLine, result.RuleId, result.Level));
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    private static string Place(string path, int line, string ruleId, string level)
    {
        return $"{path}({line}): {ruleId} {level}";
    }

    private static void CommitBaseline(SandboxedRepository repository)
    {
        repository.Write("commitfence.json", /*lang=json,strict*/ """{ "rules": [] }""");
        repository.Write(RootConfigPath, RootConfig);
        repository.Write(NestedConfigPath, NestedConfig);
        repository.Write(TopPath, Class("Top", string.Empty));
        repository.Write(NestedPath, Class("Nested", string.Empty));
        repository.Git("add", "-A");
        repository.Git("commit", "-q", "-m", "baseline");
    }

    private static void WriteChanges(SandboxedRepository repository)
    {
        repository.Write(TopPath, Class("Top", "\n\n    public int Second;\n"));
        repository.Write(NestedPath, Class("Nested", "\n\n    public int Second;\n"));
    }

    private static void WriteUnrelatedSettings(SandboxedRepository repository)
    {
        repository.Write(RootConfigPath, Unrelated + RootConfig);
        repository.Write(NestedConfigPath, Unrelated + NestedConfig);
    }

    private static void WriteBodies(SandboxedRepository repository, string operators, string getters, string above = "")
    {
        repository.Write(TopPath, above + "public class Top\n{\n" + operators + "}\n");
        repository.Write(NestedPath, above + "public class Nested\n{\n" + getters + "}\n");
    }

    private static string Operators(string type)
    {
        return $"    public static implicit operator {type}(Top top) => 0;\n    public static int operator +(Top top, {type} more) => 0;\n";
    }

    private static string Getter(string name)
    {
        return $"    public int {name} {{ get => 1; }}\n";
    }

    private static void WriteBodySettings(SandboxedRepository repository, string root, string nested)
    {
        repository.Write(RootConfigPath, root);
        repository.Write(NestedConfigPath, nested);
    }

    // the preference is on line 2 with the severity of the conversions, and the other operators have theirs on line 3
    private static string OperatorSettings(string conversions, string others)
    {
        return "[*.cs]\ncsharp_style_expression_bodied_operators = false:" + conversions + "\ndotnet_diagnostic.IDE0024.severity = " + others + "\n";
    }

    // properties on line 2 and accessors on line 3
    private static string PropertySettings(string properties)
    {
        return "[*.cs]\ncsharp_style_expression_bodied_properties = " + properties + "\ncsharp_style_expression_bodied_accessors = false:warning\n";
    }

    private static string Class(string name, string more)
    {
        return "public class " + name + "\n{\n    public int First;\n" + more + "}\n";
    }

    private static void AssertOpens(FindingViewModel finding, OpenLineRequests opened, OpenLineRequest expected)
    {
        Assert.True(finding.HasSetting);
        Assert.True(finding.HasOpenActions);
        Assert.True(finding.OpenLineCommand.CanExecute(null));

        finding.OpenLineCommand.Execute(null);

        Assert.Equal(expected, opened.Last);
    }

    private static void AssertOpensNothing(ReviewViewModel model, string version, List<string> shownRules)
    {
        var top = FindingIn(model, TopPath);
        var nested = FindingIn(model, NestedPath);
        var opened = new OpenLineRequests();

        model.OpenLineRequested += opened.OnOpenLineRequested;

        Assert.StartsWith("From .editorconfig " + version + ", set for *.cs on line 2", top.SourceLine, StringComparison.Ordinal);
        Assert.StartsWith("From src/.editorconfig " + version + ", set for *.cs on line 3", nested.SourceLine, StringComparison.Ordinal);

        foreach(var finding in new FindingViewModel[] { top, nested })
        {
            Assert.False(finding.HasSetting);
            Assert.False(finding.HasOpenActions);
            Assert.False(finding.OpenLineCommand.CanExecute(null));
            finding.OpenLineCommand.Execute(null);
            AssertNoRulePage(finding, shownRules);
        }

        Assert.Empty(opened.Requests);
    }

    private static void AssertNoRulePage(FindingViewModel finding, List<string> shownRules)
    {
        Assert.False(finding.CanOpenRule);
        finding.OpenRuleCommand.Execute(null);
        Assert.Empty(shownRules);
    }

    private static FindingViewModel FindingIn(ReviewViewModel model, string path)
    {
        foreach(var group in model.FileGroups)
        {
            if(string.CompareOrdinal(group.Path, path) == 0)
                return Assert.Single(group.Findings);
        }

        Assert.Fail($"no finding is shown for {path}: {model.BannerText}");

        return null;
    }

    private static async Task<ReviewViewModel> ReviewAsync(SandboxedRepository repository, int choice, List<string> shownRules)
    {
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