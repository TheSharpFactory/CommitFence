using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Texts;
using CF.Tests.Toolchain.Support;
using Xunit;
using ReviewResults = CF.Tests.Review.Support.ReviewResults;

namespace CF.Tests.Toolchain;

/// <summary>
/// The builds that cannot be played from a script: the installed SDK compiles real projects, so that the repository's
/// settings, the retry, the analyzer and the evidence are tried together.
/// </summary>
public sealed class ToolchainRealTests
{
    private static string ConsumerUnit { get; } = "Consumer (net11.0)";

    private static string OldBreach { get; } = """
        namespace Consumer;

        public class Old
        {
            private int _count = 1;

            public int Count()
            {
                return _count;
            }
        }

        """;

    private static string Gate { get; } = """
        namespace Consumer;

        public class Gate
        {
            public System.DateTime Read()
            {
        #if REQUIRED_SYMBOL
                return System.DateTime.Now;
        #else
                return System.DateTime.MinValue;
        #endif
            }
        }

        """;

    private static string ClockRule { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "TEAM012",
                    "language": "csharp",
                    "for": "usage",
                    "severity": "block",
                    "title": "Use IClock, not DateTime.Now",
                    "where": { "target": "System.DateTime.Now" },
                    "forbid": true
                }
            ]
        }

        """;

    /// <summary>The build preserves repository imports and suppressions and reports a meaning breach.</summary>
    [Fact]
    public void TeamBuildPreservesImportsSuppressionsAndMeaning()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, ".editorconfig", "root = true\n\n[*.cs]\ndotnet_diagnostic.IDE0044.severity = error\ndotnet_diagnostic.CA1050.severity = suggestion\n");
            TreeFiles.Write(tree, "Directory.Build.props", "<Project>\n  <PropertyGroup>\n    <CustomAfterDirectoryBuildTargets>$(MSBuildThisFileDirectory)repository.targets</CustomAfterDirectoryBuildTargets>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "repository.targets", "<Project>\n  <PropertyGroup>\n    <DefineConstants>$(DefineConstants);REQUIRED_SYMBOL</DefineConstants>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Library/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Library/Greeter.cs", "namespace Library;\n\npublic static class Greeter\n{\n    private static int _calls = 1;\n\n    public static int One()\n    {\n        return _calls;\n    }\n}\n");
            TreeFiles.Write(tree, "Consumer/Consumer.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <GenerateDocumentationFile>true</GenerateDocumentationFile>\n    <NoWarn>$(NoWarn);CS1591</NoWarn>\n    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>\n  </PropertyGroup>\n  <ItemGroup>\n    <ProjectReference Include=\"..\\Library\\Library.csproj\" />\n  </ItemGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Consumer/Old.cs", OldBreach);
            TreeFiles.Write(tree, "Consumer/Gate.cs", Gate);
            TreeFiles.Write(tree, "Consumer/Bad.cs", "public class Bad\n{\n}\n");
            TreeFiles.Write(tree, "commitfence.json", ClockRule);
            var before = TreeContents.OutsideBuildOutputs(tree);
            var data = Path.Combine(folder.Path, "data");
            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var harness = ReviewHarness.ForCSharp(runner, data, new FolderSnapshots(tree), new EmptyTreeGit());

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the change",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[] { ReviewHarness.Changed("Consumer/Gate.cs", ChangeStatus.Added), ReviewHarness.Changed("Consumer/Bad.cs", ChangeStatus.Added) },
                Note = string.Empty
            }, new List<string>()));

            // a wrong verdict says what the review saw: on another system that is the only evidence there is
            Assert.True(review.ExitCode == ExitCode.Blocked, BuildCoverage.ReviewEvidence(review));
            Assert.Equal(CoverageStatus.Reviewed, BuildCoverage.SingleNamed(review.Coverage, ConsumerUnit).Status);
            Assert.False(BuildCoverage.HasUnreviewed(review.Coverage));

            // the symbol comes from the repository's own targets, the analyzer from CommitFence: together they make the breach visible
            var clock = ReviewResults.SingleFinding(review.Findings, "TEAM012");

            Assert.Equal("Consumer/Gate.cs", clock.File);
            Assert.Equal(TextPieces.PiecesOf(Gate, '\n').IndexOf("        return System.DateTime.Now;") + 1, clock.Line);
            Assert.Equal(Severity.Block, clock.Severity);

            // the old breaches and the suppressed warning stay out, a suggestion of the compiler arrives as a warning
            Assert.False(HasOldOrSuppressedFinding(review.Findings));
            var suggestion = ReviewResults.SingleFinding(review.Findings, "CA1050");

            Assert.Equal(Severity.Warn, suggestion.Severity);
            Assert.Equal("Consumer/Bad.cs", suggestion.File);

            // nothing of the review is left in the tree besides build outputs
            Assert.Equal(before, TreeContents.OutsideBuildOutputs(tree));
        }
    }

    private static ReviewResult WholeReview(ReviewHarness harness, IReadOnlyList<ChangedFile> files)
    {
        return harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
        {
            Label = "the whole tree",
            BeforeTree = "tree-before",
            Tree = "tree-after",
            Files = files,
            Note = string.Empty
        }));
    }

    /// <summary>A whole review reuses evidence for an unchanged dependent until its editorconfig changes.</summary>
    [Fact]
    public void WholeReviewTakesAnUnchangedDependentFromWhatWasKeptUntilAnEditorConfigChangesIt()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "Library/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Library/Greeter.cs", "namespace Library;\n\npublic static class Greeter\n{\n    public static int One()\n    {\n        return 1;\n    }\n}\n");
            TreeFiles.Write(tree, "Consumer/Consumer.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n  <ItemGroup>\n    <ProjectReference Include=\"..\\Library\\Library.csproj\" />\n  </ItemGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Consumer/Use.cs", "namespace Consumer;\n\npublic static class Use\n{\n    public static int Go()\n    {\n        return Library.Greeter.One();\n    }\n}\n");
            TreeFiles.Write(tree, "Consumer/Sub/Hidden.cs", "namespace Consumer;\n\nclass Hidden\n{\n}\n");
            TreeFiles.Write(tree, "commitfence.json", TreeFiles.NoRules);
            var files = new List<ChangedFile>
            {
                ReviewHarness.Changed("Library/Greeter.cs"),
                ReviewHarness.Changed("Consumer/Use.cs"),
                ReviewHarness.Changed("Consumer/Sub/Hidden.cs"),
                ReviewHarness.Changed("Library/Library.csproj"),
                ReviewHarness.Changed("Consumer/Consumer.csproj")
            };
            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());

            var first = WholeReview(harness, files);
            var second = WholeReview(harness, files);

            TreeFiles.Write(tree, "Consumer/Sub/.editorconfig", "[*.cs]\ndotnet_diagnostic.IDE0040.severity = warning\n");
            var third = WholeReview(harness, files);

            Assert.Equal(CoverageStatus.Reviewed, BuildCoverage.SingleNamed(first.Coverage, ConsumerUnit).Status);
            Assert.False(HasKeptCoverage(first.Coverage));
            Assert.Contains("kept", BuildCoverage.SingleNamed(second.Coverage, ConsumerUnit).Reason, StringComparison.Ordinal);
            Assert.Equal(FindingFiles(first.Findings), FindingFiles(second.Findings));
            Assert.False(ReviewResults.HasFinding(first.Findings, "IDE0040"));

            // the file the compiler was given changed, so the project was compiled again and the new warning is there
            Assert.Equal(string.Empty, BuildCoverage.SingleNamed(third.Coverage, ConsumerUnit).Reason);
            var warning = ReviewResults.SingleFinding(third.Findings, "IDE0040");

            Assert.Equal("Consumer/Sub/Hidden.cs", warning.File);
        }
    }

    /// <summary>Offline restore ignores both configured and additional feeds.</summary>
    [Fact]
    public void OfflineRestoreIgnoresConfiguredAndAdditionalFeeds()
    {
        using(var folder = new LinkedFolder())
        using(var configured = new LoopbackFeed())
        using(var additional = new LoopbackFeed())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "NuGet.config", $"<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"configured\" value=\"{configured.Address}\" />\n  </packageSources>\n</configuration>\n");
            TreeFiles.Write(tree, "Library/Library.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <RestoreAdditionalProjectSources>{additional.Address}</RestoreAdditionalProjectSources>\n    <NuGetAudit>false</NuGetAudit>\n  </PropertyGroup>\n  <ItemGroup>\n    <PackageReference Include=\"Missing.Package\" Version=\"1.0.0\" />\n  </ItemGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Library/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "commitfence.json", TreeFiles.NoRules);
            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));

            // the control: an ordinary restore of this fixture does reach both feeds, so that no connection below means something
            var ordinary = runner.Run(new ProcessRequest
            {
                FileName = "dotnet",
                Arguments = new string[] { "restore", Path.Combine(tree, "Library", "Library.csproj"), "-nologo" },
                WorkingFolder = tree,
                Environment = new Dictionary<string, string>(StringComparer.Ordinal),
                TimeLimit = TimeSpan.FromMinutes(5)
            });

            Assert.NotEqual(0, ordinary.ExitCode);
            Assert.True(configured.Connections > 0, "the configured feed was never asked: " + ordinary.Output);
            Assert.True(additional.Connections > 0, "the additional feed was never asked: " + ordinary.Output);
            configured.Forget();
            additional.Forget();
            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the change",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[] { ReviewHarness.Changed("Library/Greeter.cs") },
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(0, configured.Connections);
            Assert.Equal(0, additional.Connections);
            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            var entry = ReviewResults.SingleFailedCoverage(review.Coverage);

            Assert.Equal("Library (net11.0)", entry.What);
            Assert.Contains("Missing.Package", entry.Reason, StringComparison.Ordinal);
            Assert.Contains("while online", entry.Reason, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A package asked for with a floating version is restored from the machine's packages folder when no feed can be asked, although the repository maps every package to its own feed.
    /// </summary>
    [Fact]
    public void OfflineRestoreResolvesFloatingVersionFromThePackagesFolder()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var feed = Path.Combine(folder.Path, "feed");
            var packageProject = Path.Combine(folder.Path, "package", "Sample.Floating.csproj");
            var library = Path.Combine(tree, "Library", "Library.csproj");
            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));

            TreeFiles.Write(folder.Path, "package/Sample.Floating.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <Version>1.0.3</Version>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(folder.Path, "package/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "NuGet.config", $"<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"team\" value=\"{feed}\" />\n  </packageSources>\n  <packageSourceMapping>\n    <packageSource key=\"team\">\n      <package pattern=\"*\" />\n    </packageSource>\n  </packageSourceMapping>\n</configuration>\n");
            TreeFiles.Write(tree, "Library/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <NuGetAudit>false</NuGetAudit>\n  </PropertyGroup>\n  <ItemGroup>\n    <PackageReference Include=\"Sample.Floating\" Version=\"1.*\" />\n  </ItemGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Library/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "commitfence.json", TreeFiles.NoRules);

            // the package reaches the machine's packages folder the ordinary way, from the repository's feed; then the feed is gone
            var packed = RunDotnet(runner, folder.Path, new string[] { "pack", packageProject, "-o", feed, "-nologo" });
            var ordinary = RunDotnet(runner, tree, new string[] { "restore", library, "-nologo" });

            Assert.True(packed.ExitCode == 0, "the package was not made: " + packed.Output + packed.Error);
            Assert.True(ordinary.ExitCode == 0, "the ordinary restore did not pass: " + ordinary.Output + ordinary.Error);
            Directory.Delete(feed, true);
            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the change",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[] { ReviewHarness.Changed("Library/Greeter.cs") },
                Note = string.Empty
            }, new List<string>()));
            var entry = SingleBuildCoverage(review);

            Assert.Equal("Library (net11.0)", entry.What);
            Assert.True(entry.Status == CoverageStatus.Reviewed, "the build was not reviewed: " + entry.Reason);
            Assert.Equal(ExitCode.Passed, review.ExitCode);
        }
    }

    /// <summary>
    /// A package that is only in a fallback folder the repository's configuration names is found when no feed can be asked.
    /// </summary>
    [Fact]
    public void OfflineRestoreFindsPackageInFallbackFolderOfTheRepository()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var feed = Path.Combine(folder.Path, "feed");
            var shared = Path.Combine(folder.Path, "shared");
            var packages = Path.Combine(folder.Path, "packages");
            var home = Path.Combine(folder.Path, "home");
            var packageProject = Path.Combine(folder.Path, "package", "Sample.Shared.csproj");
            var library = Path.Combine(tree, "Library", "Library.csproj");
            var filler = new IsolatedProcessRunner(home, shared);

            TreeFiles.Write(folder.Path, "package/Sample.Shared.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <Version>1.0.3</Version>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(folder.Path, "package/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "NuGet.config", $"<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"team\" value=\"{feed}\" />\n  </packageSources>\n</configuration>\n");
            TreeFiles.Write(tree, "Library/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <NuGetAudit>false</NuGetAudit>\n  </PropertyGroup>\n  <ItemGroup>\n    <PackageReference Include=\"Sample.Shared\" Version=\"1.0.3\" />\n  </ItemGroup>\n</Project>\n");
            TreeFiles.Write(tree, "Library/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "commitfence.json", TreeFiles.NoRules);

            // the package reaches the shared folder the way an image of a machine fills one: a restore whose packages folder it is
            var packed = RunDotnet(filler, folder.Path, new string[] { "pack", packageProject, "-o", feed, "-nologo" });
            var filled = RunDotnet(filler, tree, new string[] { "restore", library, "-nologo" });

            Assert.True(packed.ExitCode == 0, "the package was not made: " + packed.Output + packed.Error);
            Assert.True(filled.ExitCode == 0, "the shared folder was not filled: " + filled.Output + filled.Error);

            // then the feed is gone, the repository names the shared folder as a fallback, and the machine's own packages folder is empty
            Directory.Delete(feed, true);
            Directory.CreateDirectory(packages);
            TreeFiles.Write(tree, "NuGet.config", $"<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"team\" value=\"{feed}\" />\n  </packageSources>\n  <fallbackPackageFolders>\n    <add key=\"shared\" value=\"{shared}\" />\n  </fallbackPackageFolders>\n</configuration>\n");
            var harness = ReviewHarness.ForCSharp(new IsolatedProcessRunner(home, packages), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the change",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[] { ReviewHarness.Changed("Library/Greeter.cs") },
                Note = string.Empty
            }, new List<string>()));
            var entry = SingleBuildCoverage(review);

            Assert.Equal("Library (net11.0)", entry.What);
            Assert.True(entry.Status == CoverageStatus.Reviewed, "the build was not reviewed: " + entry.Reason);
            Assert.Equal(ExitCode.Passed, review.ExitCode);
            Assert.False(Directory.Exists(Path.Combine(packages, "sample.shared")), "the package was copied to the machine's packages folder, so it did not come from the fallback folder");
        }
    }

    /// <summary>
    /// A property that a package sets is read as the build sees it on the first review of a tree whose packages were never
    /// restored: a rule about the project asks for what the package says, not for what the project file says alone.
    /// </summary>
    [Fact]
    public void PropertySetByPackageIsReadOnTheFirstReviewOfTheTree()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var feed = Path.Combine(folder.Path, "feed");
            var packageProject = Path.Combine(folder.Path, "package", "Sample.Marker.csproj");
            var other = Path.Combine(folder.Path, "other", "Other.csproj");
            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var consumer = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <NuGetAudit>false</NuGetAudit>\n  </PropertyGroup>\n  <ItemGroup>\n    <PackageReference Include=\"Sample.Marker\" Version=\"1.0.3\" />\n  </ItemGroup>\n</Project>\n";

            TreeFiles.Write(folder.Path, "package/Sample.Marker.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <Version>1.0.3</Version>\n  </PropertyGroup>\n  <ItemGroup>\n    <None Include=\"build/Sample.Marker.props\" Pack=\"true\" PackagePath=\"build\" />\n  </ItemGroup>\n</Project>\n");
            TreeFiles.Write(folder.Path, "package/build/Sample.Marker.props", "<Project>\n  <PropertyGroup>\n    <IsTestProject>true</IsTestProject>\n  </PropertyGroup>\n</Project>\n");
            TreeFiles.Write(folder.Path, "package/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(folder.Path, "NuGet.config", $"<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"team\" value=\"{feed}\" />\n  </packageSources>\n</configuration>\n");
            TreeFiles.Write(folder.Path, "other/Other.csproj", consumer);
            TreeFiles.Write(folder.Path, "other/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "Library/Library.csproj", consumer);
            TreeFiles.Write(tree, "Library/Greeter.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "commitfence.json", /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "TEAM-39",
                        "language": "csharp",
                        "for": "project",
                        "severity": "block",
                        "title": "The marker package stays in test projects",
                        "where": {
                            "isTestProject": { "not": "true" },
                            "packages": { "matches": "Sample.Marker" }
                        },
                        "forbid": true
                    }
                ]
            }
            """);

            // the package reaches the machine's packages folder from another project, so the tree itself was never restored
            var packed = RunDotnet(runner, folder.Path, new string[] { "pack", packageProject, "-o", feed, "-nologo" });
            var filled = RunDotnet(runner, folder.Path, new string[] { "restore", other, "-nologo" });

            Assert.True(packed.ExitCode == 0, "the package was not made: " + packed.Output + packed.Error);
            Assert.True(filled.ExitCode == 0, "the packages folder was not filled: " + filled.Output + filled.Error);
            Assert.False(Directory.Exists(Path.Combine(tree, "Library", "obj")), "the tree was restored before its first review");

            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the change",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[]
                {
                    new ChangedFile
                    {
                        Path = "Library/Library.csproj",
                        Language = "csharp",
                        Status = ChangeStatus.Modified,
                        ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
                    },
                    ReviewHarness.Changed("Library/Greeter.cs")
                },
                Note = string.Empty
            }, new List<string>()));
            var entry = SingleBuildCoverage(review);

            Assert.True(entry.Status == CoverageStatus.Reviewed, "the build was not reviewed: " + entry.Reason);
            Assert.Empty(review.Findings);
            Assert.Equal(ExitCode.Passed, review.ExitCode);
        }
    }

    private static bool HasOldOrSuppressedFinding(IReadOnlyList<Finding> findings)
    {
        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, "IDE0044") == 0 || string.CompareOrdinal(finding.RuleId, "CS1591") == 0)
                return true;
        }

        return false;
    }

    private static bool HasKeptCoverage(IReadOnlyList<Coverage> coverage)
    {
        foreach(var entry in coverage)
        {
            if(entry.Reason.Contains("kept", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static List<string> FindingFiles(IReadOnlyList<Finding> findings)
    {
        var files = new List<string>(findings.Count);

        foreach(var finding in findings)
        {
            files.Add(finding.RuleId + "@" + finding.File);
        }

        StableSort.Sort(files, string.CompareOrdinal);

        return files;
    }

    private static Coverage SingleBuildCoverage(ReviewResult review)
    {
        var builds = new List<Coverage>();

        foreach(var entry in review.Coverage)
        {
            if(entry.Kind == CoverageKind.Build)
                builds.Add(entry);
        }

        return Assert.Single(builds);
    }

    private static ProcessResult RunDotnet(IsolatedProcessRunner runner, string workingFolder, string[] arguments)
    {
        return runner.Run(new ProcessRequest
        {
            FileName = "dotnet",
            Arguments = arguments,
            WorkingFolder = workingFolder,
            Environment = new Dictionary<string, string>(StringComparer.Ordinal),
            TimeLimit = TimeSpan.FromMinutes(5)
        });
    }
}