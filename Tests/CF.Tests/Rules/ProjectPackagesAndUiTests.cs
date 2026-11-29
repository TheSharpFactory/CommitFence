using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks Central Package Management pins on project.pinnedVersions and the UI framework project properties.
/// </summary>
public sealed class ProjectPackagesAndUiTests
{
    /// <summary>Central pins count only for packages the project references without a VersionOverride.</summary>
    [Fact]
    public void CentralPackagePinsApplyOnlyToReferencedPackagesWithoutVersionOverride()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "Directory.Packages.props", """
            <Project>
              <PropertyGroup>
                <ManagePackageVersionsCentrally>True</ManagePackageVersionsCentrally>
              </PropertyGroup>
              <ItemGroup>
                <PackageVersion Include="Unused.Pinned" Version="[1.0.0]" />
                <PackageVersion Include="Ref.Pinned" Version="[2.0.0]" />
                <PackageVersion Include="Ref.Unpinned" Version="3.0.0" />
                <PackageVersion Include="Override.BasePinned" Version="[4.0.0]" />
              </ItemGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "Clean/Clean.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Ref.Unpinned" />
                <PackageReference Include="Override.BasePinned" VersionOverride="4.0.0" />
              </ItemGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "PinnedByCentral/PinnedByCentral.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="ref.pinned" />
              </ItemGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "PinnedByOverride/PinnedByOverride.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Ref.Unpinned" VersionOverride="[1.0.0]" />
              </ItemGroup>
            </Project>
            """);

            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var evaluator = new ProjectEvaluator(new DotnetTool(runner));
            var projects = new ProjectFile[]
            {
                new ProjectFile(ToolchainPaths.Combine(tree, "Clean/Clean.csproj"), "Clean"),
                new ProjectFile(ToolchainPaths.Combine(tree, "PinnedByCentral/PinnedByCentral.csproj"), "PinnedByCentral"),
                new ProjectFile(ToolchainPaths.Combine(tree, "PinnedByOverride/PinnedByOverride.csproj"), "PinnedByOverride")
            };

            var evaluations = evaluator.EvaluateAll(projects, tree);
            var units = new List<UnitFacts>();

            foreach(var evaluation in evaluations)
            {
                Assert.Null(evaluation.Failure);
                var unit = evaluation.Units[0];

                units.Add(new UnitFacts
                {
                    PartKey = unit.PartKeyIn(tree),
                    FactLines = Array.Empty<string>(),
                    ClosingLine = string.Empty,
                    Declarations = Array.Empty<MeaningDeclaration>(),
                    Uses = Array.Empty<MeaningUse>()
                });
            }

            var answers = MeaningAnswerBuilder.Build(units, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
            var applier = new MeaningApplier(new MeaningIndex(answers));

            var cleanArtifact = ReadProjectArtifact(applier, tree, "Clean/Clean.csproj");
            var centralArtifact = ReadProjectArtifact(applier, tree, "PinnedByCentral/PinnedByCentral.csproj");
            var overrideArtifact = ReadProjectArtifact(applier, tree, "PinnedByOverride/PinnedByOverride.csproj");

            Assert.False(ReadFlag(cleanArtifact, "pinnedVersions"));
            Assert.True(ReadFlag(centralArtifact, "pinnedVersions"));
            Assert.True(ReadFlag(overrideArtifact, "pinnedVersions"));

            var rule = new RuleDefinition
            {
                Id = "CR39-1",
                Language = "csharp",
                ArtifactType = "project",
                Severity = Severity.Block,
                Title = "No pinned package versions",
                Where = Array.Empty<RuleCondition>(),
                Require = new RuleCondition[] { new RuleCondition("pinnedVersions", Comparison.Is, new PropertyValue[] { PropertyValue.FromBoolean(false) }) },
                Forbid = false,
                Paths = Array.Empty<string>(),
                Enabled = true
            };

            Assert.Empty(RuleEvaluator.Evaluate(rule, new Artifact[] { cleanArtifact }));
            Assert.Single(RuleEvaluator.Evaluate(rule, new Artifact[] { centralArtifact }));
            Assert.Single(RuleEvaluator.Evaluate(rule, new Artifact[] { overrideArtifact }));

            // End-to-end whole review with an unreferenced central pin in Directory.Packages.props passes.
            TreeFiles.Write(tree, "NoPackages/NoPackages.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "NoPackages/Program.cs", "namespace NoPackages;\n\npublic static class Program\n{\n    public static void Main()\n    {\n    }\n}\n");
            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CR39-1",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "No pinned package versions",
                        "require": { "pinnedVersions": false }
                    }
                ]
            }
            """);

            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var reviewFiles = new List<ChangedFile>
            {
                new ChangedFile
                {
                    Path = "NoPackages/NoPackages.csproj",
                    Language = "csharp",
                    Status = ChangeStatus.Modified,
                    ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
                },
                new ChangedFile
                {
                    Path = "NoPackages/Program.cs",
                    Language = "csharp",
                    Status = ChangeStatus.Modified,
                    ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
                }
            };
            var wholeReview = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole clean",
                BeforeTree = "before",
                Tree = "after",
                Files = reviewFiles,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Passed, wholeReview.ExitCode);

            foreach(var finding in wholeReview.Findings)
            {
                Assert.NotEqual("CR39-1", finding.RuleId);
            }
        }
    }

    /// <summary>Evaluates useWPF, useWindowsForms, and useMaui across target frameworks and case variations.</summary>
    [Fact]
    public void EvaluatesUseWpfUseWindowsFormsAndUseMauiAcrossTargetFrameworks()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "WpfApp/WpfApp.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0-windows</TargetFramework>
                <UseWPF>True</UseWPF>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "MultiWpf/MultiWpf.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net11.0;net11.0-windows</TargetFrameworks>
              </PropertyGroup>
              <PropertyGroup Condition="'$(TargetFramework)' == 'net11.0-windows'">
                <UseWPF>true</UseWPF>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "WinFormsApp/WinFormsApp.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0-windows</TargetFramework>
                <UseWindowsForms>true</UseWindowsForms>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "MauiApp/MauiApp.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <UseMaui>True</UseMaui>
              </PropertyGroup>
            </Project>
            """);

            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var evaluator = new ProjectEvaluator(new DotnetTool(runner));
            var projects = new ProjectFile[]
            {
                new ProjectFile(ToolchainPaths.Combine(tree, "WpfApp/WpfApp.csproj"), "WpfApp"),
                new ProjectFile(ToolchainPaths.Combine(tree, "MultiWpf/MultiWpf.csproj"), "MultiWpf"),
                new ProjectFile(ToolchainPaths.Combine(tree, "WinFormsApp/WinFormsApp.csproj"), "WinFormsApp"),
                new ProjectFile(ToolchainPaths.Combine(tree, "MauiApp/MauiApp.csproj"), "MauiApp")
            };

            var evaluations = evaluator.EvaluateAll(projects, tree);
            var units = new List<UnitFacts>();

            foreach(var evaluation in evaluations)
            {
                Assert.Null(evaluation.Failure);
                var unit = evaluation.Units[0];

                units.Add(new UnitFacts
                {
                    PartKey = unit.PartKeyIn(tree),
                    FactLines = Array.Empty<string>(),
                    ClosingLine = string.Empty,
                    Declarations = Array.Empty<MeaningDeclaration>(),
                    Uses = Array.Empty<MeaningUse>()
                });
            }

            var answers = MeaningAnswerBuilder.Build(units, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
            var applier = new MeaningApplier(new MeaningIndex(answers));

            Assert.True(ReadProjectFlag(applier, tree, "WpfApp/WpfApp.csproj", "useWPF"));
            Assert.False(ReadProjectFlag(applier, tree, "WpfApp/WpfApp.csproj", "useWindowsForms"));
            Assert.False(ReadProjectFlag(applier, tree, "WpfApp/WpfApp.csproj", "useMaui"));

            Assert.True(ReadProjectFlag(applier, tree, "MultiWpf/MultiWpf.csproj", "useWPF"));

            Assert.False(ReadProjectFlag(applier, tree, "WinFormsApp/WinFormsApp.csproj", "useWPF"));
            Assert.True(ReadProjectFlag(applier, tree, "WinFormsApp/WinFormsApp.csproj", "useWindowsForms"));
            Assert.False(ReadProjectFlag(applier, tree, "WinFormsApp/WinFormsApp.csproj", "useMaui"));

            Assert.False(ReadProjectFlag(applier, tree, "MauiApp/MauiApp.csproj", "useWPF"));
            Assert.False(ReadProjectFlag(applier, tree, "MauiApp/MauiApp.csproj", "useWindowsForms"));
            Assert.True(ReadProjectFlag(applier, tree, "MauiApp/MauiApp.csproj", "useMaui"));
        }
    }

    /// <summary>Rules using useWPF, useWindowsForms, or useMaui require CommitFence 1.0.0.8.</summary>
    /// <param name="condition">The UI property condition passed to <c>--where</c>.</param>
    [Theory]
    [InlineData("useWPF=true")]
    [InlineData("useWindowsForms=true")]
    [InlineData("useMaui=true")]
    public void RulesUsingUiProjectPropertiesAskForVersion1008(string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "UI", "--for", "project", "--title", "Warn on UI framework", "--where", condition, "--forbid");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }

    private static bool ReadProjectFlag(MeaningApplier applier, string tree, string relativePath, string property)
    {
        return ReadFlag(ReadProjectArtifact(applier, tree, relativePath), property);
    }

    private static Artifact ReadProjectArtifact(MeaningApplier applier, string tree, string relativePath)
    {
        var fullPath = ToolchainPaths.Combine(tree, relativePath);
        var codeFile = new CodeFile(relativePath, "csharp", File.ReadAllText(fullPath));
        var syntaxArtifacts = new CSharpCodeReader().Read(codeFile);
        var enriched = applier.Apply(codeFile, syntaxArtifacts);

        return Assert.Single(enriched);
    }

    private static bool ReadFlag(Artifact project, string property)
    {
        var propertyValue = project.FindProperty(property);

        Assert.NotNull(propertyValue);

        return propertyValue.Value.Flag;
    }
}