using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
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