using System;
using System.Collections.Generic;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Reader;
using CF.Tests.Review.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks project and solution ownership, syntax reading, XML exemptions, and the review of project and solution files.</summary>
public sealed class ProjectAndSolutionFactsTests
{
    private static readonly string[] _expectedEndings = new string[] { ".cs", ".csproj", ".slnx", ".sln" };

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

    /// <summary>An XML allow comment above the project element sets aside a project rule breach in a review of a change.</summary>
    [Fact]
    public void AnXmlAllowCommentSetsAsideAProjectRuleFinding()
    {
        using(var harness = new ReviewHarness())
        {
            TreeFiles.Write(harness.RepositoryFolder, "App/App.csproj", "<Project Sdk=\"Wrong.Sdk\">\n  <PropertyGroup>\n    <OutputType>Exe</OutputType>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(harness.RepositoryFolder, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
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
            harness.UseCSharp();
            var files = new List<ChangedFile>
            {
                new ChangedFile
                {
                    Path = "App/App.csproj",
                    Language = "csharp",
                    Status = ChangeStatus.Added,
                    ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
                }
            };

            var review = harness.ReviewChangeSet(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = harness.CommitFolder("after"),
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal("App/App.csproj", SingleFinding(review.Findings, "CR37-SDK").File);

            // an XML allow comment above <Project> exempts a project rule breach
            TreeFiles.Write(harness.RepositoryFolder, "App/App.csproj", """
            <!-- commitfence:allow CR37-SDK: legacy project -->
            <Project Sdk="Wrong.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
              </PropertyGroup>
            </Project>
            """);

            var exempted = harness.ReviewChangeSet(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = harness.CommitFolder("after"),
                Files = files,
                Note = string.Empty
            }));

            AssertNoFinding(exempted.Findings, "CR37-SDK");
            SingleExemption(exempted.ExemptedFindings, "CR37-SDK", "legacy project");
        }
    }

    /// <summary>A solution-only push in a repository without commitfence.json passes, as it did when solution files were not read.</summary>
    [Fact]
    public void SolutionOnlyPushWithoutSettingsPasses()
    {
        using(var harness = new ReviewHarness())
        {
            var tree = harness.RepositoryFolder;

            TreeFiles.Write(tree, "src/App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "src/App/App.cs", "namespace App;\n\npublic sealed class App\n{\n}\n");
            TreeFiles.Write(tree, "App.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\n");

            harness.UseCSharp();
            var slnChange = new List<ChangedFile> { new ChangedFile
            {
                Path = "App.sln",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            } };

            var review = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "solution edit",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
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
        using(var harness = new ReviewHarness())
        {
            var tree = harness.RepositoryFolder;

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

            harness.UseCSharp();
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

            var withoutSolutionRule = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "solution edit",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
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

            var slnxReview = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "slnx edit",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
                Files = slnxChange,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Passed, slnxReview.ExitCode);
            Assert.Equal(ReviewOutcome.Clean, slnxReview.Outcome);
            Assert.Empty(slnxReview.Skipped);

            var slnReview = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "sln edit",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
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
        using(var harness = new ReviewHarness())
        {
            var tree = harness.RepositoryFolder;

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

            harness.UseCSharp();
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

            var noProjectOrSolutionRules = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "malformed xml",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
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

            var withSolutionRule = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "malformed slnx",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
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

            var withProjectRule = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "malformed csproj",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Incomplete, withProjectRule.ExitCode);
            var failedCsproj = SingleFailedCoverage(withProjectRule.Coverage);

            Assert.Equal("obj/Fixture.csproj", failedCsproj.What);
            Assert.Contains("line 1", failedCsproj.Reason, StringComparison.Ordinal);
        }
    }

    /// <summary>A project rule that the text of the .csproj answers blocks it, read as it is written.</summary>
    [Fact]
    public void ASyntaxRuleBlocksAProjectFileReadAsItIsWritten()
    {
        using(var harness = new ReviewHarness())
        {
            var tree = harness.RepositoryFolder;

            TreeFiles.Write(tree, "obj/Fixture.csproj", "<Project Sdk=\"Wrong.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net9.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            harness.UseCSharp();
            var changes = new List<ChangedFile> { new ChangedFile
            {
                Path = "obj/Fixture.csproj",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            } };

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

            var syntaxStillBlocks = harness.ReviewChangeSet(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "unevaluated csproj with sdk rule",
                BeforeTree = "before",
                Tree = harness.CommitFolder("after"),
                Files = changes,
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Blocked, syntaxStillBlocks.ExitCode);
            var sdkFinding = Assert.Single(syntaxStillBlocks.Findings);

            Assert.Equal("CR37-SDK", sdkFinding.RuleId);
            Assert.Equal("obj/Fixture.csproj", sdkFinding.File);
        }
    }

    private static string ReadText(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Text;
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
}