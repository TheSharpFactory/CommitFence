using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The desktop's folder review and the command line's review --all on the same repository with a folder excluded through
/// "commitfence settings". The desktop's Review screen runs a folder review through the review service composed as the program
/// composes it; the command line is the program itself, started as a process. Both must leave out the same folder, report the
/// same findings, count the same files and reach the same verdict.
/// </summary>
public sealed class FolderExclusionParityTests
{
    private static string DocumentedRule { get; } = /*lang=json,strict*/ """{"id":"PAR-DOC","language":"csharp","for":"method","severity":"block","title":"A method has documentation","require":{"documentationPresent":true}}""";

    private static string ProjectFile { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <EnableNETAnalyzers>false</EnableNETAnalyzers>\n  </PropertyGroup>\n</Project>\n";

    private static string Pattern { get; } = "**/Generated";

    private static string OrderPath { get; } = "src/Lib/Order.cs";

    private static string MadePath { get; } = "src/Lib/Generated/Made.cs";

    private static string BrokenPath { get; } = "src/Lib/Generated/Broken.cs";

    private static string KeptPath { get; } = "src/Lib/GeneratedCode/Kept.cs";

    private static string Method { get; } = "    public int A(int x)\n    {\n        return x;\n    }\n";

    private static string Broken { get; } = "namespace Demo;\n\npublic class Broken\n{\n    public int A(int x\n    {\n        return x +;\n";

    private static int MethodLine { get; } = 5;

    /// <summary>
    /// Before the folder is excluded the desktop's review of the whole repository reports the breach under Generated and says the
    /// file that does not parse could not be reviewed. With the exclusion saved by the command line, the desktop's review of the
    /// whole repository and of src, and review --all of the same targets, report the same two breaches outside Generated, the
    /// sibling GeneratedCode included, count the same files as reviewed, give no reason for an incomplete review and find the
    /// same verdict: findings that block.
    /// </summary>
    [AvaloniaFact]
    public async Task TheDesktopAndReviewAllLeaveOutTheSameSavedFolder()
    {
        using(var repository = new SandboxedRepository())
        {
            CommitFixture(repository);

            var before = await ReviewFolderOnDesktopAsync(repository, string.Empty);

            Assert.Contains(Location(MadePath), DesktopFindings(before));
            Assert.True(PanelFiles.SingleWithPath(before.Panel.Files, BrokenPath).IsNotReviewed, BrokenPath + " is shown as reviewed");

            var saved = repository.RunCommandLine("settings", "exclude-folder", Pattern);

            Assert.True(saved.ExitCode == 0, saved.Output + saved.Error);

            var expected = new List<string> { Location(KeptPath), Location(OrderPath) };
            var targets = new string[] { string.Empty, "src" };

            for(var i = 0; i < targets.Length; i++)
            {
                var command = ReviewAll(repository, targets[i]);
                var run = ReadRun(repository);
                var target = targets[i].Length == 0 ? string.Empty : Path.Combine(repository.Folder, targets[i]);
                var model = await ReviewFolderOnDesktopAsync(repository, target);
                var what = "the review of '" + targets[i] + "'";

                Assert.True(command.ExitCode == 1, what + " ended with " + command.ExitCode + ": " + command.Output + command.Error);
                Assert.Equal(expected, CommandLineFindings(run));
                Assert.Equal(expected, DesktopFindings(model));
                Assert.Equal("blocked", run.Properties.Outcome);
                Assert.Empty(run.Properties.Coverage.Entries);
                Assert.Equal(VerdictKind.FolderFindings, model.Verdict.Kind);
                Assert.False(model.Reasons.HasAny, what + " on the desktop has reasons: " + ReasonsText(model));
                Assert.Equal(run.Properties.Coverage.Reviewed, ReviewedFiles(model));
                Assert.Equal("3 in this folder, 2 with findings", model.Panel.Head);
                AssertNothingUnderGenerated(command.Output, model);
            }
        }
    }

    /// <summary>
    /// The settings with the documentation rule, a project below src, a breach in it, one under Generated beside a file that
    /// does not parse, and one in the sibling GeneratedCode, committed.
    /// </summary>
    private static void CommitFixture(SandboxedRepository repository)
    {
        repository.Write(".gitignore", "bin/\nobj/\n");
        repository.Write("commitfence.json", "{ \"rules\": [" + DocumentedRule + "] }\n");
        repository.Write("src/Lib/Lib.csproj", ProjectFile);
        repository.Write(OrderPath, Class("Order"));
        repository.Write(MadePath, Class("Made"));
        repository.Write(BrokenPath, Broken);
        repository.Write(KeptPath, Class("Kept"));
        repository.Git("add", "-A");
        repository.Git("commit", "-q", "-m", "initial");
    }

    /// <summary>
    /// Opens the Review screen on the repository with the review service the program composes, chooses a folder, picks the target
    /// when one is given and runs it, as a person does.
    /// </summary>
    private static async Task<ReviewViewModel> ReviewFolderOnDesktopAsync(SandboxedRepository repository, string target)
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

        model.SelectedChoice = model.Choices[2];
        Assert.True(model.IsFolderChosen);

        if(target.Length > 0)
            model.UseTarget(target);

        await model.RunCommand.ExecuteAsync(null);

        Assert.True(model.HasResult, "the desktop shows no result: " + model.BannerText);

        return model;
    }

    /// <summary>
    /// The review service as the composition root builds it for both programs, with git and the language started in the
    /// repository's environment and the data folder in the repository's own folder.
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

    /// <summary>
    /// Review --all of the target, from the repository's top, with a SARIF report written outside it; the plain text stays on
    /// the console.
    /// </summary>
    private static ProcessResult ReviewAll(SandboxedRepository repository, string target)
    {
        File.Delete(repository.ReportPath);

        if(target.Length == 0)
            return repository.RunCommandLine("review", "--all", "--format", "sarif", "--output", repository.ReportPath);

        return repository.RunCommandLine("review", "--all", target, "--format", "sarif", "--output", repository.ReportPath);
    }

    private static SarifRun ReadRun(SandboxedRepository repository)
    {
        var log = Assert.IsType<SarifLog>(JsonSerializer.Deserialize(File.ReadAllText(repository.ReportPath), SarifJsonContext.Default.SarifLog));

        return Assert.Single(log.Runs);
    }

    /// <summary>
    /// Every finding of the SARIF run as "path(line): rule, level", in order.
    /// </summary>
    private static List<string> CommandLineFindings(SarifRun run)
    {
        var found = new List<string>();

        foreach(var result in run.Results)
        {
            var place = Assert.Single(result.Locations).PhysicalLocation;

            found.Add(Location(place.ArtifactLocation.Uri, place.Region.StartLine, result.RuleId, result.Level));
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    /// <summary>
    /// Every finding the desktop lists, under its file, in the same form and order.
    /// </summary>
    private static List<string> DesktopFindings(ReviewViewModel model)
    {
        var found = new List<string>();

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                Assert.True(finding.Line.HasValue, $"{group.Path}: {finding.RuleId} has no line");
                found.Add(Location(group.Path, finding.Line.Value, finding.RuleId, finding.IsBlock ? "error" : "warning"));
            }
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    /// <summary>
    /// Neither the console text nor the desktop's findings and Files panel name a file under the folder left out.
    /// </summary>
    private static void AssertNothingUnderGenerated(string commandOutput, ReviewViewModel model)
    {
        Assert.DoesNotContain("/Generated/", commandOutput, StringComparison.Ordinal);

        foreach(var group in model.FileGroups)
        {
            Assert.DoesNotContain("/Generated/", group.Path, StringComparison.Ordinal);
        }

        foreach(var file in model.Panel.Files)
        {
            Assert.DoesNotContain("/Generated/", file.Path, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The files the desktop's folder review shows as reviewed: those with findings, which it lists in the main column and leaves
    /// out of the Files panel, and the panel's rows that are not marked as not reviewed.
    /// </summary>
    private static int ReviewedFiles(ReviewViewModel model)
    {
        var reviewed = model.FileGroups.Count;

        foreach(var file in model.Panel.Files)
        {
            if(!file.IsNotReviewed)
                reviewed++;
        }

        return reviewed;
    }

    private static string ReasonsText(ReviewViewModel model)
    {
        var text = new StringBuilder();

        foreach(var reason in model.Reasons.All)
        {
            text.Append(reason.About).Append(": ").Append(reason.Failed).Append(": ").Append(reason.Message).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// The breach of the documentation rule in a file of the fixture: every class has its one method on the same line.
    /// </summary>
    private static string Location(string path)
    {
        return Location(path, MethodLine, "PAR-DOC", "error");
    }

    private static string Location(string path, int line, string ruleId, string level)
    {
        return $"{path}({line}): {ruleId}, {level}";
    }

    /// <summary>
    /// A public class in the namespace Demo with one method that has no documentation, on line 5.
    /// </summary>
    private static string Class(string name)
    {
        return "namespace Demo;\n\npublic class " + name + "\n{\n" + Method + "}\n";
    }
}