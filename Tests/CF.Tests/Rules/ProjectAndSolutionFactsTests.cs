using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks project and solution ownership, syntax reading, XML exemptions, and MSBuild evaluation facts.</summary>
public sealed class ProjectAndSolutionFactsTests
{
    private static readonly string[] _expectedEndings = new string[] { ".cs", ".csproj", ".slnx", ".sln" };

    private static string ProjectRules { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "CR37-1",
                    "language": "csharp",
                    "for": "project",
                    "severity": "block",
                    "title": "Project must match team settings",
                    "require": {
                        "targetFramework": "net11.0",
                        "nullable": ["", "disable"],
                        "implicitUsings": ["", "disable"],
                        "generateDocumentationFile": "true",
                        "enforceCodeStyleInBuild": "true"
                    }
                },
                {
                    "id": "CR37-2",
                    "language": "csharp",
                    "for": "solution",
                    "severity": "block",
                    "title": "Solutions must use slnx",
                    "require": { "format": "slnx" }
                },
                {
                    "id": "CR38-1",
                    "language": "csharp",
                    "for": "project",
                    "severity": "block",
                    "title": "Executables set English resource languages",
                    "where": { "outputType": ["Exe", "WinExe"] },
                    "require": {
                        "satelliteResourceLanguages": "en-US;en",
                        "resourceLanguages": "en"
                    }
                },
                {
                    "id": "CR39-1",
                    "language": "csharp",
                    "for": "project",
                    "severity": "block",
                    "title": "No pinned package versions or lock files",
                    "require": {
                        "pinnedVersions": false,
                        "restorePackagesWithLockFile": ["", "false"]
                    }
                }
            ]
        }
        """;

    /// <summary>The C# language owns .cs, .csproj, .slnx, and .sln files.</summary>
    [Fact]
    public void CSharpLanguageOwnsProjectAndSolutionEndings()
    {
        using(var folder = new TestFolder())
        {
            var language = new CSharpLanguage(new FakeDotnet(folder.Path), new SystemFileSystem(), new TestDataFolder(folder.Path));

            Assert.Equal(_expectedEndings, language.FileEndings);
            Assert.True(language.OwnsFile("src/App.cs"));
            Assert.True(language.OwnsFile("src/App.CSPROJ"));
            Assert.True(language.OwnsFile("App.slnx"));
            Assert.True(language.OwnsFile("Legacy.SLN"));
            Assert.False(language.OwnsFile("Directory.Build.props"));
            Assert.False(language.OwnsFile("packages.lock.json"));
        }
    }

    /// <summary>A .csproj yields one whole-file project artifact with its file name and Sdk attribute.</summary>
    [Fact]
    public void CsprojGivesProjectArtifactWithNameAndSdk()
    {
        var reader = new CSharpCodeReader();
        var file = new CodeFile("src/Demo/Demo.csproj", "csharp", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");

        var artifacts = reader.Read(file);

        var project = Assert.Single(artifacts);

        Assert.Equal("project", project.Type);
        Assert.True(project.Reach.IsWholeFile);
        Assert.Equal("Demo.csproj", ReadText(project, "name"));
        Assert.Equal("Microsoft.NET.Sdk", ReadText(project, "sdk"));
        Assert.False(reader.HasConditionalSections(file));

        var withoutSdk = new CodeFile("Old.csproj", "csharp", "<Project>\n</Project>\n");
        var oldProject = Assert.Single(reader.Read(withoutSdk));

        Assert.Equal(string.Empty, ReadText(oldProject, "sdk"));

        var broken = new CodeFile("Broken.csproj", "csharp", "<Project>");
        var thrown = (CodeReadException)null;

        try
        {
            reader.Read(broken);
        }
        catch(CodeReadException exception)
        {
            thrown = exception;
        }

        Assert.NotNull(thrown);
    }

    /// <summary>A .sln yields format sln without XML parsing; a .slnx yields format slnx.</summary>
    [Fact]
    public void SolutionFilesGiveWholeFileArtifactsWithFormat()
    {
        var reader = new CSharpCodeReader();
        var sln = new CodeFile("Legacy.sln", "csharp", "Microsoft Visual Studio Solution File, Format Version 12.00\n# not <xml\n");
        var slnx = new CodeFile("Modern.slnx", "csharp", "<Solution>\n  <Project Path=\"App/App.csproj\" />\n</Solution>\n");

        var slnArtifact = Assert.Single(reader.Read(sln));

        Assert.Equal("solution", slnArtifact.Type);
        Assert.True(slnArtifact.Reach.IsWholeFile);
        Assert.Equal("sln", ReadText(slnArtifact, "format"));
        Assert.False(reader.HasConditionalSections(sln));

        var slnxArtifact = Assert.Single(reader.Read(slnx));

        Assert.Equal("solution", slnxArtifact.Type);
        Assert.True(slnxArtifact.Reach.IsWholeFile);
        Assert.Equal("slnx", ReadText(slnxArtifact, "format"));
    }

    /// <summary>XML comments carry allow exemptions in project and slnx files, and .sln has none.</summary>
    [Fact]
    public void XmlFilesReadAllowCommentsAndSlnHasNone()
    {
        using(var folder = new TestFolder())
        {
            var language = new CSharpLanguage(new FakeDotnet(folder.Path), new SystemFileSystem(), new TestDataFolder(folder.Path));
            var csproj = new CodeFile("App.csproj", "csharp", "<!-- commitfence:allow CR37-1: legacy project -->\n<Project Sdk=\"Microsoft.NET.Sdk\">\n</Project>\n");
            var slnx = new CodeFile("App.slnx", "csharp", "<!-- commitfence:allow CR37-2: migration in progress -->\n<Solution />\n");
            var sln = new CodeFile("App.sln", "csharp", "<!-- commitfence:allow CR37-2: ignored in sln -->\n");

            var csprojExemption = Assert.Single(language.ReadExemptions(csproj));

            Assert.Equal("CR37-1", csprojExemption.RuleId);
            Assert.Equal("legacy project", csprojExemption.Reason);
            Assert.Equal(1, csprojExemption.Line);
            Assert.True(csprojExemption.CommentOnlyLine);

            var slnxExemption = Assert.Single(language.ReadExemptions(slnx));

            Assert.Equal("CR37-2", slnxExemption.RuleId);
            Assert.Equal("migration in progress", slnxExemption.Reason);

            Assert.Empty(language.ReadExemptions(sln));
        }
    }

    /// <summary>A value inherited from Directory.Build.props is evaluated by MSBuild and checked by project rules.</summary>
    [Fact]
    public void DirectoryBuildPropsValuesAreEvaluatedOnProjectArtifacts()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "Directory.Build.props", """
            <Project>
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <GenerateDocumentationFile>true</GenerateDocumentationFile>
                <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
                <SatelliteResourceLanguages>en-US;en</SatelliteResourceLanguages>
                <ResourceLanguages>en</ResourceLanguages>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "App/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "App/Program.cs", "namespace App;\n\n/// <summary>Entry point.</summary>\npublic static class Program\n{\n    /// <summary>Runs the app.</summary>\n    public static void Main()\n    {\n    }\n}\n");
            TreeFiles.Write(tree, "Legacy.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\n");
            TreeFiles.Write(tree, "commitfence.json", ProjectRules);

            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var files = new List<ChangedFile>
        {
            new ChangedFile
            {
                Path = "App/App.csproj",
                Language = "csharp",
                Status = ChangeStatus.Added,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            },
            new ChangedFile
            {
                Path = "App/Program.cs",
                Language = "csharp",
                Status = ChangeStatus.Added,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            },
            new ChangedFile
            {
                Path = "Legacy.sln",
                Language = "csharp",
                Status = ChangeStatus.Added,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            }
        };

            var review = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            AssertNoFinding(review.Findings, "CR37-1");
            AssertNoFinding(review.Findings, "CR38-1");
            AssertNoFinding(review.Findings, "CR39-1");
            var slnFinding = SingleFinding(review.Findings, "CR37-2");

            Assert.Equal("Legacy.sln", slnFinding.File);

            // an XML allow comment above <Project> exempts a project rule breach
            TreeFiles.Write(tree, "App/App.csproj", """
            <!-- commitfence:allow CR38-1: legacy executable -->
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <ResourceLanguages></ResourceLanguages>
              </PropertyGroup>
            </Project>
            """);

            var exempted = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = files,
                Note = string.Empty
            }));

            AssertNoFinding(exempted.Findings, "CR38-1");
            SingleExemption(exempted.ExemptedFindings, "CR38-1", "legacy executable");
        }
    }

    /// <summary>MSBuild evaluation surfaces pinned PackageReference versions, sorted package names, multi-target frameworks, and lock-file settings.</summary>
    [Fact]
    public void PinnedPackageVersionAndPackagesAreReadFromMsBuildEvaluation()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "Directory.Build.props", """
            <Project>
              <PropertyGroup>
                <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "Lib/Lib.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net9.0;net11.0</TargetFrameworks>
                <RootNamespace>Custom.Lib</RootNamespace>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Zeta.Pkg" Version="2.0.0" />
                <PackageReference Include="Alpha.Pkg" Version="[1.2.3]" />
              </ItemGroup>
            </Project>
            """);

            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var evaluator = new ProjectEvaluator(new DotnetTool(runner));
            var projectPath = ToolchainPaths.Combine(tree, "Lib/Lib.csproj");
            var evaluations = evaluator.EvaluateAll(new ProjectFile[] { new ProjectFile(projectPath, "Lib") }, tree);

            var evaluation = Assert.Single(evaluations);

            Assert.Null(evaluation.Failure);

            var unit = evaluation.Units[0];
            var unitFacts = new UnitFacts
            {
                PartKey = unit.PartKeyIn(tree),
                FactLines = Array.Empty<string>(),
                ClosingLine = string.Empty,
                Declarations = Array.Empty<MeaningDeclaration>(),
                Uses = Array.Empty<MeaningUse>()
            };
            var answers = MeaningAnswerBuilder.Build(new UnitFacts[] { unitFacts }, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
            var codeFile = new CodeFile("Lib/Lib.csproj", "csharp", File.ReadAllText(projectPath));
            var syntaxArtifacts = new CSharpCodeReader().Read(codeFile);
            var enriched = new MeaningApplier(new MeaningIndex(answers)).Apply(codeFile, syntaxArtifacts);

            var project = Assert.Single(enriched);

            Assert.Equal("net9.0;net11.0", ReadText(project, "targetFramework"));
            Assert.Equal("Custom.Lib", ReadText(project, "rootNamespace"));
            Assert.Equal("true", ReadText(project, "restorePackagesWithLockFile"));
            Assert.Equal("Alpha.Pkg, Zeta.Pkg", ReadText(project, "packages"));
            Assert.True(ReadFlag(project, "pinnedVersions"));
        }
    }

    /// <summary>A solution-only push in a repository without commitfence.json passes, as it did when solution files were not read.</summary>
    [Fact]
    public void SolutionOnlyPushWithoutSettingsPasses()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "src/App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "src/App/App.cs", "namespace App;\n\npublic sealed class App\n{\n}\n");
            TreeFiles.Write(tree, "App.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\n");

            var harness = ReviewHarness.ForCSharp(new FakeDotnet(tree), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var slnChange = new List<ChangedFile> { new ChangedFile
            {
                Path = "App.sln",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            } };

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "solution edit",
                BeforeTree = "before",
                Tree = "after",
                Files = slnChange,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Passed, review.ExitCode);
            Assert.Empty(review.Skipped);
        }
    }

    /// <summary>A solution-only push reviews complete when only other-kind meaning rules exist, and still applies solution rules.</summary>
    [Fact]
    public void SolutionOnlyPushReviewsCompleteWithOtherMeaningRulesAndAppliesSolutionRules()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "src/App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "src/App/App.cs", "namespace App;\n\npublic sealed class App\n{\n}\n");
            TreeFiles.Write(tree, "App.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\n");
            TreeFiles.Write(tree, "App.slnx", "<Solution>\n  <Project Path=\"src/App/App.csproj\" />\n</Solution>\n");
            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CLASS01",
                        "language": "csharp",
                        "for": "class",
                        "severity": "block",
                        "title": "Public classes must be documented",
                        "where": { "declaredAccess": "public" },
                        "require": { "documentationPresent": true }
                    }
                ]
            }
            """);

            var harness = ReviewHarness.ForCSharp(new FakeDotnet(tree), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var slnChange = new List<ChangedFile> { new ChangedFile
            {
                Path = "App.sln",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            } };
            var slnxChange = new List<ChangedFile> { new ChangedFile
            {
                Path = "App.slnx",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            } };

            var withoutSolutionRule = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "solution edit",
                BeforeTree = "before",
                Tree = "after",
                Files = slnChange,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Passed, withoutSolutionRule.ExitCode);
            Assert.Equal(ReviewOutcome.Clean, withoutSolutionRule.Outcome);
            Assert.Empty(withoutSolutionRule.Skipped);
            AssertAllCoverageReviewed(withoutSolutionRule.Coverage);

            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CLASS01",
                        "language": "csharp",
                        "for": "class",
                        "severity": "block",
                        "title": "Public classes must be documented",
                        "where": { "declaredAccess": "public" },
                        "require": { "documentationPresent": true }
                    },
                    {
                        "id": "CR37-2",
                        "language": "csharp",
                        "for": "solution",
                        "severity": "block",
                        "title": "Solutions must use slnx",
                        "require": { "format": "slnx" }
                    }
                ]
            }
            """);

            var slnxReview = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "slnx edit",
                BeforeTree = "before",
                Tree = "after",
                Files = slnxChange,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Passed, slnxReview.ExitCode);
            Assert.Equal(ReviewOutcome.Clean, slnxReview.Outcome);
            Assert.Empty(slnxReview.Skipped);

            var slnReview = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "sln edit",
                BeforeTree = "before",
                Tree = "after",
                Files = slnChange,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Blocked, slnReview.ExitCode);
            Assert.Empty(slnReview.Skipped);
            var finding = Assert.Single(slnReview.Findings);

            Assert.Equal("CR37-2", finding.RuleId);
            Assert.Equal("App.sln", finding.File);
        }
    }

    /// <summary>Malformed .csproj or .slnx XML does not make a review incomplete without applicable rules, and reports the XML error and line when a rule exists.</summary>
    [Fact]
    public void MalformedXmlProjectOrSolutionOnlyFailsWhenApplicableRuleExists()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "App.slnx", "<Solution>");
            TreeFiles.Write(tree, "obj/Fixture.csproj", "<Project>");
            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "TEAM010",
                        "language": "csharp",
                        "for": "if-statement",
                        "severity": "block",
                        "title": "No braces around a single-line if",
                        "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
                        "require": { "braces": false }
                    }
                ]
            }
            """);

            var harness = ReviewHarness.ForCSharp(new FakeDotnet(tree), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var changes = new List<ChangedFile>
        {
            new ChangedFile
            {
                Path = "App.slnx",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            },
            new ChangedFile
            {
                Path = "obj/Fixture.csproj",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            }
        };

            var noProjectOrSolutionRules = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "malformed xml",
                BeforeTree = "before",
                Tree = "after",
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Passed, noProjectOrSolutionRules.ExitCode);
            Assert.Equal(ReviewOutcome.Clean, noProjectOrSolutionRules.Outcome);
            AssertAllCoverageReviewed(noProjectOrSolutionRules.Coverage);

            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CR37-2",
                        "language": "csharp",
                        "for": "solution",
                        "severity": "block",
                        "title": "Solutions must use slnx",
                        "require": { "format": "slnx" }
                    }
                ]
            }
            """);

            var withSolutionRule = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "malformed slnx",
                BeforeTree = "before",
                Tree = "after",
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Incomplete, withSolutionRule.ExitCode);
            var failedSlnx = SingleFailedCoverage(withSolutionRule.Coverage);

            Assert.Equal("App.slnx", failedSlnx.What);
            Assert.Contains("line 1", failedSlnx.Reason, StringComparison.Ordinal);

            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CR37-1",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "Projects target net11.0",
                        "require": { "targetFramework": "net11.0" }
                    }
                ]
            }
            """);

            var withProjectRule = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "malformed csproj",
                BeforeTree = "before",
                Tree = "after",
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Incomplete, withProjectRule.ExitCode);
            var failedCsproj = SingleFailedCoverage(withProjectRule.Coverage);

            Assert.Equal("obj/Fixture.csproj", failedCsproj.What);
            Assert.Contains("line 1", failedCsproj.Reason, StringComparison.Ordinal);
        }
    }

    /// <summary>An unevaluated .csproj marks build-dependent project rules not run for that file while syntax project rules still run.</summary>
    [Fact]
    public void UnevaluatedProjectMarksMeaningRulesNotRunWhileSyntaxRulesStillRun()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "obj/Fixture.csproj", "<Project Sdk=\"Wrong.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net9.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CR37-1",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "Projects target net11.0",
                        "require": { "targetFramework": "net11.0" }
                    },
                    {
                        "id": "CR37-NAME",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "Fixture project name check",
                        "require": { "name": "Fixture.csproj" }
                    }
                ]
            }
            """);

            var harness = ReviewHarness.ForCSharp(new FakeDotnet(tree), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var changes = new List<ChangedFile> { new ChangedFile
            {
                Path = "obj/Fixture.csproj",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            } };

            var incomplete = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "unevaluated csproj",
                BeforeTree = "before",
                Tree = "after",
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Incomplete, incomplete.ExitCode);
            Assert.Equal(ReviewOutcome.Incomplete, incomplete.Outcome);
            Assert.True(HasSkippedSentence(incomplete.Skipped, "CR37-1 was not run:", "obj/Fixture.csproj"));
            Assert.False(HasSkippedPrefix(incomplete.Skipped, "CR37-NAME was not run:"));

            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CR37-1",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "Projects target net11.0",
                        "require": { "targetFramework": "net11.0" }
                    },
                    {
                        "id": "CR37-SDK",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "Projects use Microsoft.NET.Sdk",
                        "require": { "sdk": "Microsoft.NET.Sdk" }
                    }
                ]
            }
            """);

            var syntaxStillBlocks = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "unevaluated csproj with sdk rule",
                BeforeTree = "before",
                Tree = "after",
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Blocked, syntaxStillBlocks.ExitCode);
            var sdkFinding = Assert.Single(syntaxStillBlocks.Findings);

            Assert.Equal("CR37-SDK", sdkFinding.RuleId);
            Assert.Equal("obj/Fixture.csproj", sdkFinding.File);
            Assert.True(HasSkippedSentence(syntaxStillBlocks.Skipped, "CR37-1 was not run:", "obj/Fixture.csproj"));
        }
    }

    /// <summary>Multi-targeted projects keep uniform property values and join differing values by semicolon in TargetFrameworks order.</summary>
    [Fact]
    public void MultiTargetProjectJoinsDifferingPropertiesInTargetFrameworksOrder()
    {
        var catalog = new CSharpArtifactCatalog();
        var projectType = catalog.FindArtifactType("project");

        Assert.NotNull(projectType);
        var nullableProperty = projectType.FindProperty("nullable");
        var nullableDescription = nullableProperty == null ? string.Empty : nullableProperty.Description;

        Assert.Contains("TargetFrameworks", nullableDescription, StringComparison.Ordinal);
        Assert.Contains(";", nullableDescription, StringComparison.Ordinal);

        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "Multi/Multi.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net9.0;net11.0</TargetFrameworks>
                <RootNamespace>Custom.Multi</RootNamespace>
              </PropertyGroup>
              <PropertyGroup Condition="'$(TargetFramework)' == 'net9.0'">
                <Nullable>disable</Nullable>
              </PropertyGroup>
              <PropertyGroup Condition="'$(TargetFramework)' == 'net11.0'">
                <Nullable>enable</Nullable>
              </PropertyGroup>
              <ItemGroup Condition="'$(TargetFramework)' == 'net9.0'">
                <PackageReference Include="Beta.Pkg" Version="1.0.0" />
              </ItemGroup>
              <ItemGroup Condition="'$(TargetFramework)' == 'net11.0'">
                <PackageReference Include="Alpha.Pkg" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """);

            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var evaluator = new ProjectEvaluator(new DotnetTool(runner));
            var projectPath = ToolchainPaths.Combine(tree, "Multi/Multi.csproj");
            var evaluations = evaluator.EvaluateAll(new ProjectFile[] { new ProjectFile(projectPath, "Multi") }, tree);

            var evaluation = Assert.Single(evaluations);

            Assert.Null(evaluation.Failure);

            var unit = evaluation.Units[0];
            var unitFacts = new UnitFacts
            {
                PartKey = unit.PartKeyIn(tree),
                FactLines = Array.Empty<string>(),
                ClosingLine = string.Empty,
                Declarations = Array.Empty<MeaningDeclaration>(),
                Uses = Array.Empty<MeaningUse>()
            };
            var answers = MeaningAnswerBuilder.Build(new UnitFacts[] { unitFacts }, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
            var codeFile = new CodeFile("Multi/Multi.csproj", "csharp", File.ReadAllText(projectPath));
            var syntaxArtifacts = new CSharpCodeReader().Read(codeFile);
            var enriched = new MeaningApplier(new MeaningIndex(answers)).Apply(codeFile, syntaxArtifacts);

            var project = Assert.Single(enriched);

            Assert.Equal("net9.0;net11.0", ReadText(project, "targetFramework"));
            Assert.Equal("disable;enable", ReadText(project, "nullable"));
            Assert.Equal("Custom.Multi", ReadText(project, "rootNamespace"));
            Assert.Equal(string.Empty, ReadText(project, "implicitUsings"));
            Assert.Equal("Alpha.Pkg, Beta.Pkg", ReadText(project, "packages"));

            var reversed = new ProjectFactBuilder("Multi/Multi.csproj", "net11.0;net9.0");

            reversed.AddUnitProperties(new Dictionary<string, string>(StringComparer.Ordinal) { ["Nullable"] = "enable", ["RootNamespace"] = "Custom.Multi" });
            reversed.AddUnitProperties(new Dictionary<string, string>(StringComparer.Ordinal) { ["Nullable"] = "disable", ["RootNamespace"] = "Custom.Multi" });
            var reversedFact = reversed.Build();

            Assert.Equal("enable;disable", reversedFact.Nullable);
            Assert.Equal("Custom.Multi", reversedFact.RootNamespace);
        }
    }

    private static string ReadText(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Text;
    }

    private static bool ReadFlag(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Flag;
    }

    private static void AssertNoFinding(IReadOnlyList<Finding> findings, string ruleId)
    {
        foreach(var finding in findings)
        {
            Assert.NotEqual(ruleId, finding.RuleId);
        }
    }

    private static Finding SingleFinding(IReadOnlyList<Finding> findings, string ruleId)
    {
        var matches = new List<Finding>();

        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, ruleId) == 0)
                matches.Add(finding);
        }

        return Assert.Single(matches);
    }

    private static ExemptedFinding SingleExemption(IReadOnlyList<ExemptedFinding> exemptions, string ruleId, string reason)
    {
        var matches = new List<ExemptedFinding>();

        foreach(var exemption in exemptions)
        {
            if(string.CompareOrdinal(exemption.Finding.RuleId, ruleId) == 0 && string.CompareOrdinal(exemption.Reason, reason) == 0)
                matches.Add(exemption);
        }

        return Assert.Single(matches);
    }

    private static void AssertAllCoverageReviewed(IReadOnlyList<Coverage> coverage)
    {
        foreach(var entry in coverage)
        {
            Assert.Equal(CoverageStatus.Reviewed, entry.Status);
        }
    }

    private static Coverage SingleFailedCoverage(IReadOnlyList<Coverage> coverage)
    {
        var matches = new List<Coverage>();

        foreach(var entry in coverage)
        {
            if(entry.Status == CoverageStatus.Failed)
                matches.Add(entry);
        }

        return Assert.Single(matches);
    }

    private static bool HasSkippedSentence(IReadOnlyList<string> skipped, string prefix, string pathPart)
    {
        foreach(var sentence in skipped)
        {
            if(sentence.StartsWith(prefix, StringComparison.Ordinal) && sentence.Contains(pathPart, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasSkippedPrefix(IReadOnlyList<string> skipped, string prefix)
    {
        foreach(var sentence in skipped)
        {
            if(sentence.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}