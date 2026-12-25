using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The review of named files, of staged files and of unstaged changes as the programs reach them, with real git and the C#
/// analysis: each file is checked for the style its own .editorconfig files ask for, in the version under review. The
/// language is given a process runner that refuses to start anything, so that no SDK is asked about a style finding.
/// </summary>
public sealed class EditorConfigReviewTests
{
    private static string OrderPath { get; } = "src/Order.cs";

    private static string ConfigPath { get; } = "src/.editorconfig";

    private static string Id { get; } = "IDE2000";

    private static string Off { get; } = "[*.cs]\ndotnet_style_allow_multiple_blank_lines_experimental = true\n";

    private static string Warns { get; } = "[*.cs]\ndotnet_style_allow_multiple_blank_lines_experimental = false:warning\n";

    private static string Errors { get; } = Warns + "dotnet_diagnostic.IDE2000.severity = error\n";

    private static string Misspelled { get; } = "[*.cs]\ndotnet_style_allow_multiple_blank_lines_experimental = flase:warning\n";

    // two blank lines stand before Second from the start; a change adds more
    private static string Head { get; } = "namespace Demo;\n\npublic class Order\n{\n    public int First;\n\n\n    public int Second;\n";

    private static string Committed { get; } = Head + "\n    public int Third;\n}\n";

    private static string Staged { get; } = Head + "\n\n    public int Third;\n}\n";

    private static string Working { get; } = Head + "\n\n    public int Third;\n\n\n    public int Fourth;\n}\n";

    // the three checks of the C# form, on lines 2, 3 and 4 of a file whose first section is for C#
    private static string FormWarns { get; } = "[*.cs]\ncsharp_style_namespace_declarations = file_scoped:warning\n"
        + "csharp_using_directive_placement = outside_namespace:warning\ncsharp_preferred_modifier_order = public,private,static,readonly:warning\n";

    // braces around the namespace, a using directive inside them and a class whose modifiers are out of order
    private static string Braced { get; } = "namespace Shop\n{\n    using System;\n\n    static public class Order\n    {\n    }\n}\n";

    private static string FileScoped { get; } = "using System;\n\nnamespace Shop;\n\nstatic public class Plain\n{\n}\n";

    // a statement that lacks its last semicolon: a script can be read so, a file cannot
    private static string Script { get; } = "var count = 1;\n\n\nSystem.Console.WriteLine(count)";

    /// <summary>
    /// With no team rule, a named file takes the settings of its folder and of the folders above it up to the settings
    /// file's, and none higher; the path of a file may spell that folder in another case where the system allows it.
    /// </summary>
    [Fact]
    public void ANamedFileTakesTheSettingsOfItsOwnFolderUpToTheSettingsFolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var root = Path.Combine(sandbox.Root, "outer", "team");
            var spelledOtherwise = OperatingSystem.IsWindows() ? root.ToUpperInvariant() : root;

            Write(sandbox.Root, "outer/.editorconfig", Errors);
            Write(root, "commitfence.json", ReviewSources.Settings());
            Write(root, ".editorconfig", Warns);
            Write(root, "sub/.editorconfig", "[*.cs]\ndotnet_diagnostic.IDE2000.severity = error\n");
            Write(root, "Top.cs", Committed);
            Write(root, "sub/Nested.cs", Committed);
            var files = new FileToReview[]
            {
                new FileToReview("Top.cs", Path.Combine(root, "Top.cs")),
                new FileToReview("sub/Nested.cs", Path.Combine(spelledOtherwise, "sub", "Nested.cs"))
            };

            var result = Compose(sandbox).ReviewFiles(Path.Combine(root, "commitfence.json"), files);

            var line = ReviewSources.LineOf(Committed, "Second") - 2;

            Assert.Equal(new string[] { Place("Top.cs", line, Severity.Warn), Place("sub/Nested.cs", line, Severity.Block) }, Places(result));
            Assert.Equal(new string[] { "Reviewed Top.cs", "Reviewed sub/Nested.cs" }, CoverageOf(result));

            var nested = result.RuleOf(FindingIn(result, "sub/Nested.cs")).File;

            Assert.Equal("sub/.editorconfig", nested.File);
            Assert.Equal(".editorconfig", nested.Preference.File);
            Assert.Equal(2, nested.SeveritySource.Line);
        }
    }

    /// <summary>
    /// The staged review takes the settings git holds and the unstaged review those of the working folder, and each
    /// reports only what its own lines add: the gap that was committed is in neither.
    /// </summary>
    [Fact]
    public void StagedAndUnstagedChangesEachTakeTheirOwnSettingsAndKeepToTheirLines()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "two-versions");

            repository.Write(OrderPath, Staged);
            repository.Write(ConfigPath, Errors);
            repository.Git("add", OrderPath, ConfigPath);
            repository.Write(OrderPath, Working);
            repository.Write(ConfigPath, Warns);
            var service = Compose(sandbox);

            var staged = service.ReviewChanges(repository.Folder, ReviewScope.ForStaged(), null);
            var unstaged = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(new string[] { Place(OrderPath, ReviewSources.LineOf(Staged, "Third") - 2, Severity.Block) }, Places(staged));
            Assert.Equal(new string[] { Place(OrderPath, ReviewSources.LineOf(Working, "Fourth") - 2, Severity.Warn) }, Places(unstaged));
            Assert.Equal(new string[] { "Reviewed " + OrderPath }, CoverageOf(staged));
            Assert.Equal(new string[] { "Reviewed " + OrderPath }, CoverageOf(unstaged));
            Assert.Equal("error", staged.RuleOf(staged.Findings[0]).File.SeveritySource.Value);
            Assert.Equal("warning", unstaged.RuleOf(unstaged.Findings[0]).File.Setting);
            Assert.Equal(ConfigPath, unstaged.RuleOf(unstaged.Findings[0]).File.File);
        }
    }

    /// <summary>
    /// The staged sources are those on disk and only the settings differ, turned off on disk: the staged review still
    /// checks them, the changed file in its changed lines and the new file whole.
    /// </summary>
    [Fact]
    public void AStagedSourceThatIsAlsoOnDiskIsStillCheckedByTheStagedSettings()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "same-source");

            repository.Write(OrderPath, Staged);
            repository.Write("src/New.cs", Committed);
            repository.Write(ConfigPath, Errors);
            repository.Git("add", "-A");
            repository.Write(ConfigPath, Off);

            var result = Compose(sandbox).ReviewChanges(repository.Folder, ReviewScope.ForStaged(), null);

            var added = Place("src/New.cs", ReviewSources.LineOf(Committed, "Second") - 2, Severity.Block);
            var changed = Place(OrderPath, ReviewSources.LineOf(Staged, "Third") - 2, Severity.Block);

            Assert.Equal(new string[] { added, changed }, Places(result));
            Assert.DoesNotContain("as git holds", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A setting that cannot be read leaves the files under it not reviewed, once each and with no path of this machine,
    /// while the team rule still blocks them and the other files are checked. A script git holds is said to be left out.
    /// </summary>
    [Fact]
    public void ASettingThatCannotBeReadLeavesOnlyItsFileNotReviewed()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "misspelled");
            var broken = ReviewSources.Class("Broken", "public void Run()\n{\n}\n\n\n\npublic int Other;");

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.NoRun));
            repository.Write(ConfigPath, Warns);
            repository.Write("src/bad/.editorconfig", Misspelled);
            repository.Write("src/bad/Broken.cs", broken);
            repository.Write("src/Good.cs", Committed);
            repository.Write("src/Script.cs", Script);
            repository.Git("add", "-A");
            repository.Write("src/Script.cs", "class Script\n{\n}\n");

            var result = Compose(sandbox).ReviewChanges(repository.Folder, ReviewScope.ForStaged(), null);

            var good = Place("src/Good.cs", ReviewSources.LineOf(Committed, "Second") - 2, Severity.Warn);
            var run = "EXT010 src/bad/Broken.cs:" + ReviewSources.LineOf(broken, "Run") + " Block";

            Assert.Equal(new string[] { run, good }, Places(result));
            Assert.Equal(ReviewOutcome.Blocked, result.Outcome);
            Assert.Equal(new string[] { "Failed src/bad/Broken.cs", "Reviewed src/Good.cs", "Reviewed src/Script.cs" }, CoverageOf(result));

            var reason = ReasonFor(result, "src/bad/Broken.cs");

            Assert.StartsWith("style checks not made: src/bad/.editorconfig, line 2: ", reason, StringComparison.Ordinal);
            Assert.DoesNotContain("repositories", reason, StringComparison.Ordinal);
            Assert.Contains("src/Script.cs: IDE2000 not checked", result.Summary, StringComparison.Ordinal);
            Assert.Contains("2 of 3 files reviewed", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The review of a folder below the repository's takes the settings above that folder too, and a nearer file
    /// overrides them. A folder the settings leave out is not read, whatever it holds, and a file git does not track gets
    /// neither a finding nor coverage. No team rule is needed.
    /// </summary>
    [Fact]
    public void AFolderReviewTakesTheSettingsAboveItsTargetAndKeepsToTheFilesUnderReview()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("folder-target");

            repository.Write("commitfence.json", /*lang=json,strict*/ "{ \"excludeFolders\": [\"**/Generated\"], \"rules\": [] }\n");
            repository.Write(".editorconfig", Warns);
            repository.Write("src/App/A.cs", Committed);
            repository.Write("src/App/Strict/.editorconfig", "[*.cs]\ndotnet_diagnostic.IDE2000.severity = error\n");
            repository.Write("src/App/Strict/B.cs", Committed);
            repository.Write("src/App/Generated/.editorconfig", Misspelled);
            repository.Write("src/App/Generated/Broken.cs", "class Broken {\n\n\n");
            repository.Write("src/Outside.cs", Committed);
            repository.Commit("initial");
            repository.Write("src/App/Untracked.cs", Committed);
            var target = Path.Combine(repository.Folder, "src", "App");

            var result = Compose(sandbox).ReviewChanges(repository.Folder, ReviewScope.ForWholeFolder(target), null);

            var line = ReviewSources.LineOf(Committed, "Second") - 2;

            Assert.Equal(new string[] { Place("src/App/A.cs", line, Severity.Warn), Place("src/App/Strict/B.cs", line, Severity.Block) }, Places(result));
            Assert.Equal(new string[] { "Reviewed src/App/A.cs", "Reviewed src/App/Strict/B.cs" }, CoverageOf(result));
            Assert.Contains("2 files excluded by folder settings.", result.Summary, StringComparison.Ordinal);
            Assert.Contains("A file git does not track is not part of this review.", result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("one at a time", result.Summary, StringComparison.Ordinal);

            var inherited = result.RuleOf(FindingIn(result, "src/App/A.cs")).File;
            var nested = result.RuleOf(FindingIn(result, "src/App/Strict/B.cs")).File;

            Assert.Equal(".editorconfig", inherited.File);
            Assert.NotNull(inherited.ForPath("src/App/A.cs"));
            Assert.Equal("src/App/Strict/.editorconfig", nested.File);
            Assert.Equal(".editorconfig", nested.Preference.File);
            Assert.Equal(2, nested.SeveritySource.Line);
        }
    }

    /// <summary>
    /// In a folder judged as a whole, a setting that cannot be read leaves only the files under it not reviewed, once
    /// each, while the team rule still blocks them and the other files are checked.
    /// </summary>
    [Fact]
    public void ASettingThatCannotBeReadInAWholeFolderLeavesOnlyItsFileNotReviewed()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("folder-misspelled");
            var broken = ReviewSources.Class("Broken", "public void Run()\n{\n}\n\n\n\npublic int Other;");

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.NoRun));
            repository.Write(ConfigPath, Warns);
            repository.Write("src/bad/.editorconfig", Misspelled);
            repository.Write("src/bad/Broken.cs", broken);
            repository.Write("src/Good.cs", Committed);
            repository.Commit("initial");

            var result = Compose(sandbox).ReviewChanges(repository.Folder, ReviewScope.ForWholeFolder(string.Empty), null);

            var good = Place("src/Good.cs", ReviewSources.LineOf(Committed, "Second") - 2, Severity.Warn);
            var run = "EXT010 src/bad/Broken.cs:" + ReviewSources.LineOf(broken, "Run") + " Block";

            Assert.Equal(new string[] { run, good }, Places(result));
            Assert.Equal(ReviewOutcome.Blocked, result.Outcome);
            Assert.Equal(new string[] { "Failed src/bad/Broken.cs", "Reviewed src/Good.cs" }, CoverageOf(result));
            Assert.StartsWith("style checks not made: src/bad/.editorconfig, line 2: ", ReasonFor(result, "src/bad/Broken.cs"), StringComparison.Ordinal);
            Assert.DoesNotContain("one at a time", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A file that does not parse makes the folder's files be judged one at a time: each of the others keeps its style
    /// check, and a file whose setting cannot be read is still recorded once, with the team rule judged.
    /// </summary>
    [Fact]
    public void FilesJudgedOneAtATimeInAFolderKeepTheirStyleChecks()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("folder-parse");
            var run = ReviewSources.Class("Unset", "public void Run()\n{\n}");

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.NoRun));
            repository.Write(ConfigPath, Errors);
            repository.Write("src/bad/.editorconfig", Misspelled);
            repository.Write("src/bad/Unset.cs", run);
            repository.Write("src/Broken.cs", "class Broken {\n");
            repository.Write("src/Good.cs", Committed);
            repository.Commit("initial");

            var result = Compose(sandbox).ReviewChanges(repository.Folder, ReviewScope.ForWholeFolder(string.Empty), null);

            var good = Place("src/Good.cs", ReviewSources.LineOf(Committed, "Second") - 2, Severity.Block);
            var team = "EXT010 src/bad/Unset.cs:" + ReviewSources.LineOf(run, "Run") + " Block";

            Assert.Equal(new string[] { team, good }, Places(result));
            Assert.Equal(new string[] { "Failed src/Broken.cs", "Failed src/bad/Unset.cs", "Reviewed src/Good.cs" }, CoverageOf(result));
            Assert.StartsWith("does not parse", ReasonFor(result, "src/Broken.cs"), StringComparison.Ordinal);
            Assert.StartsWith("style checks not made: src/bad/.editorconfig, line 2: ", ReasonFor(result, "src/bad/Unset.cs"), StringComparison.Ordinal);
            Assert.Contains("judged one at a time", result.Summary, StringComparison.Ordinal);
            Assert.Equal(ConfigPath, result.RuleOf(FindingIn(result, "src/Good.cs")).File.File);
        }
    }

    /// <summary>
    /// Two projects of one folder have the same global using and differ in their C#: only the one that has file-scoped
    /// namespaces is asked for them, and both get the other checks. A nested file turns the namespaces the other way round
    /// and makes the modifiers an error. The files judged by name give what the folder gives.
    /// </summary>
    [Fact]
    public void EachProjectAndFolderKeepsItsOwnChecksInAFolderAndByName()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("two-languages");

            repository.Write("commitfence.json", ReviewSources.Settings());
            repository.Write(".editorconfig", FormWarns);
            repository.Write("src/Old/Old.csproj", ProjectOf("9.0"));
            repository.Write("src/Old/Order.cs", Braced);
            repository.Write("src/New/New.csproj", ProjectOf("10.0"));
            repository.Write("src/New/Order.cs", Braced);
            repository.Write("src/New/Strict/.editorconfig", "[*.cs]\ncsharp_style_namespace_declarations = block_scoped:error\ndotnet_diagnostic.IDE0036.severity = error\n");
            repository.Write("src/New/Strict/Plain.cs", FileScoped);
            repository.Commit("initial");
            var files = new List<FileToReview>();

            foreach(var name in new string[] { "src/New/Order.cs", "src/New/Strict/Plain.cs", "src/Old/Order.cs" })
            {
                files.Add(new FileToReview(name, Path.GetFullPath(name, repository.Folder)));
            }

            var service = Compose(sandbox);

            var folder = service.ReviewChanges(repository.Folder, ReviewScope.ForWholeFolder(Path.Combine(repository.Folder, "src")), null);
            var named = service.ReviewFiles(Path.Combine(repository.Folder, "commitfence.json"), files);

            var expected = new string[]
            {
                "IDE0036 src/New/Order.cs:5 Warn",
                "IDE0036 src/New/Strict/Plain.cs:5 Block",
                "IDE0036 src/Old/Order.cs:5 Warn",
                "IDE0065 src/New/Order.cs:3 Warn",
                "IDE0065 src/Old/Order.cs:3 Warn",
                "IDE0160 src/New/Strict/Plain.cs:3 Block",
                "IDE0161 src/New/Order.cs:1 Warn"
            };

            Assert.Equal(expected, Places(folder));
            Assert.Equal(expected, Places(named));
            Assert.Equal(new string[] { "Reviewed src/New/Order.cs", "Reviewed src/New/Strict/Plain.cs", "Reviewed src/Old/Order.cs" }, CoverageOf(named));
            Assert.DoesNotContain("Failed", string.Join(' ', CoverageOf(folder)), StringComparison.Ordinal);
        }
    }

    private static string ProjectOf(string languageVersion)
    {
        return "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <LangVersion>" + languageVersion
            + "</LangVersion>\n  </PropertyGroup>\n  <ItemGroup>\n    <Using Include=\"System.Text\" />\n  </ItemGroup>\n</Project>\n";
    }

    private static SandboxRepository CommittedRepository(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);

        repository.Write("commitfence.json", ReviewSources.Settings());
        repository.Write(OrderPath, Committed);
        repository.Commit("initial");

        return repository;
    }

    private static ReviewService Compose(GitSandbox sandbox)
    {
        var fileSystem = new SystemFileSystem();
        var git = new GitCommandLine(sandbox.Runner);
        var languages = new List<ILanguage> { new CSharpLanguage(new NoProcessRunner(), fileSystem) };

        return CompositionRoot.CreateReviewService(new ReviewServiceRequest
        {
            Parts = new CompositionParts
            {
                FileSystem = fileSystem,
                Clock = new SystemClock(),
                ProcessRunner = sandbox.Runner,
                DataFolder = new FixedDataFolder(sandbox.DataFolder),
                Git = git,
                ProductInfo = new ProductInfoService()
            },
            Languages = languages,
            Analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() },
            SettingsFile = new SettingsFile(fileSystem, new SettingsReader(languages)),
            History = new MemoryHistory(),
            Status = git,
            UnstagedChanges = new UnstagedGitChanges(sandbox.Runner)
        });
    }

    private static void Write(string folder, string name, string text)
    {
        var path = Path.GetFullPath(name, folder);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }

    private static string Place(string file, int line, Severity severity)
    {
        return Id + " " + file + ":" + line + " " + severity;
    }

    private static List<string> Places(ReviewResult result)
    {
        var places = new List<string>();

        foreach(var finding in result.Findings)
        {
            places.Add(finding.RuleId + " " + finding.File + ":" + finding.Line + " " + finding.Severity);
        }

        places.Sort(string.CompareOrdinal);

        return places;
    }

    private static List<string> CoverageOf(ReviewResult result)
    {
        var entries = new List<string>();

        foreach(var entry in result.Coverage)
        {
            if(entry.Kind == CoverageKind.File)
                entries.Add(entry.Status + " " + entry.What);
        }

        entries.Sort(string.CompareOrdinal);

        return entries;
    }

    private static Finding FindingIn(ReviewResult result, string file)
    {
        foreach(var finding in result.Findings)
        {
            if(string.CompareOrdinal(finding.File, file) == 0)
                return finding;
        }

        throw new InvalidOperationException("No finding in " + file);
    }

    private static string ReasonFor(ReviewResult result, string file)
    {
        foreach(var entry in result.Coverage)
        {
            if(string.CompareOrdinal(entry.What, file) == 0)
                return entry.Reason;
        }

        throw new InvalidOperationException("No coverage of " + file);
    }
}