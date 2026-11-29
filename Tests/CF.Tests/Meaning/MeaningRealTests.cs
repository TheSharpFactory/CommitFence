using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// The push that only the compiler can judge: a type changes folders, and callers nobody edited now break a layer direction.
/// </summary>
public sealed class MeaningRealTests
{
    private static readonly string[] _builtUnits = new string[] { "Shop (net11.0)", "Shop.Reports (net11.0)" };

    private static string Settings { get; } = /*lang=json,strict*/ """
        {
            "rules": [],
            "structure": {
                "modules": {
                    "domain": [ "folder:src/Shop/Domain/**" ],
                    "infrastructure": [ "folder:src/Shop/Infrastructure/**" ],
                    "reports": [ "project:Shop.Reports" ]
                },
                "directions": {
                    "allow": [ "infrastructure -> domain", "reports -> domain" ]
                }
            }
        }

        """;

    private static string Calculator { get; } = "namespace Shop.Domain;\n\npublic class PriceCalculator\n{\n    public decimal Total(decimal amount)\n    {\n        return amount * 2;\n    }\n}\n";

    private static string Factory { get; } = "namespace Shop.Domain;\n\npublic static class PriceFactory\n{\n    public static PriceCalculator Create()\n    {\n        return new PriceCalculator();\n    }\n}\n";

    private static string Orders { get; } = "namespace Shop.Domain;\n\npublic class OrderService\n{\n    private readonly PriceCalculator _calculator = new PriceCalculator();\n\n    public decimal Place(decimal amount)\n    {\n        return _calculator.Total(amount);\n    }\n\n    public decimal PlaceInferred(decimal amount)\n    {\n        var calculator = PriceFactory.Create();\n        return calculator.Total(amount);\n    }\n}\n";

    private static string Monthly { get; } = "using Shop.Domain;\n\nnamespace Shop.Reports;\n\npublic class MonthlyReport\n{\n    public decimal Build(decimal amount)\n    {\n        var calculator = new PriceCalculator();\n        return calculator.Total(amount);\n    }\n}\n";

    private static string Legacy { get; } = "namespace Shop.Reports;\n\npublic class LegacyReport\n{\n    public string Run(string name)\n    {\n        return Shop.Infrastructure.SqlHelper.Quote(name);\n    }\n}\n";

    private static string Sql { get; } = "namespace Shop.Infrastructure;\n\npublic static class SqlHelper\n{\n    public static string Quote(string value)\n    {\n        return \"'\" + value + \"'\";\n    }\n}\n";

    // what a repository can do to keep our analyzer from working: switch analyzers off, silence and raise its notes, turn warnings into errors
    private static string HostileProps { get; } = "<Project>\n  <PropertyGroup>\n    <RunAnalyzers>false</RunAnalyzers>\n    <RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>\n    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>\n    <NoWarn>$(NoWarn);CFM001;CFM999</NoWarn>\n    <WarningsAsErrors>$(WarningsAsErrors);CFM001;CFM999</WarningsAsErrors>\n  </PropertyGroup>\n</Project>\n";

    private static string HostileEditorConfig { get; } = "root = true\n\n[*.cs]\ndotnet_analyzer_diagnostic.severity = none\ndotnet_diagnostic.CFM001.severity = none\ndotnet_diagnostic.CFM999.severity = error\n";

    private static void WriteShop(string tree, bool isMoved)
    {
        TreeFiles.Write(tree, "src/Shop/Shop.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <Nullable>enable</Nullable>\n    <ImplicitUsings>enable</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n");
        TreeFiles.Write(tree, "src/Shop.Reports/Shop.Reports.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <Nullable>enable</Nullable>\n    <ImplicitUsings>enable</ImplicitUsings>\n  </PropertyGroup>\n  <ItemGroup>\n    <ProjectReference Include=\"..\\Shop\\Shop.csproj\" />\n  </ItemGroup>\n</Project>\n");
        TreeFiles.Write(tree, "src/Shop/" + (isMoved ? "Infrastructure" : "Domain") + "/PriceCalculator.cs", Calculator);
        TreeFiles.Write(tree, "src/Shop/Domain/PriceFactory.cs", Factory);
        TreeFiles.Write(tree, "src/Shop/Domain/OrderService.cs", Orders);
        TreeFiles.Write(tree, "src/Shop/Infrastructure/SqlHelper.cs", Sql);
        TreeFiles.Write(tree, "src/Shop.Reports/MonthlyReport.cs", Monthly);
        TreeFiles.Write(tree, "src/Shop.Reports/LegacyReport.cs", Legacy);
        TreeFiles.Write(tree, "Directory.Build.props", HostileProps);
        TreeFiles.Write(tree, ".editorconfig", HostileEditorConfig);
        TreeFiles.Write(tree, "commitfence.json", Settings);
    }

    /// <summary>Moving a type to a forbidden layer produces blocking findings on untouched callers.</summary>
    [Fact]
    public void MovingTypeAcrossFolderBoundaryBlocksUntouchedCallers()
    {
        using(var folder = new LinkedFolder())
        {
            var before = Path.Combine(folder.Path, "before");
            var after = Path.Combine(folder.Path, "after");

            WriteShop(before, false);
            WriteShop(after, true);
            var beforeContents = TreeContents.OutsideBuildOutputs(before);
            var afterContents = TreeContents.OutsideBuildOutputs(after);
            var snapshots = new FolderSnapshots(after);

            snapshots.Add("tree-before", before);
            snapshots.Add("tree-after", after);
            var runner = new IsolatedProcessRunner(Path.Combine(folder.Path, "home"), Path.Combine(folder.Path, "packages"));
            var harness = ReviewHarness.ForCSharp(runner, Path.Combine(folder.Path, "data"), snapshots, new EmptyTreeGit());
            var moved = new ChangedFile
            {
                Path = "src/Shop/Infrastructure/PriceCalculator.cs",
                Language = "csharp",
                Status = ChangeStatus.Renamed,
                ChangedLines = new List<LineRange> { LineRange.ForWholeFile() },
                PreviousPath = "src/Shop/Domain/PriceCalculator.cs"
            };

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the move",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[] { moved },
                Note = string.Empty
            }, new List<string>()));

            // nothing but the callers' own lines: the field, the call and the inferred local of one class, the return type of the factory, the local of the other project
            // a wrong verdict says what the review saw: on another system that is the only evidence there is
            Assert.True(review.ExitCode == ExitCode.Blocked, BuildCoverage.ReviewEvidence(review));
            var found = MeaningFindingLocations.OrderedLines(review.Findings);
            var expected = new List<string>
            {
                "src/Shop/Domain/OrderService.cs:" + MeaningSourceLines.FirstContaining(Orders, "private readonly PriceCalculator"),
                "src/Shop/Domain/OrderService.cs:" + MeaningSourceLines.FirstContaining(Orders, "_calculator.Total"),
                "src/Shop/Domain/OrderService.cs:" + MeaningSourceLines.FirstContaining(Orders, "var calculator = PriceFactory"),
                "src/Shop/Domain/PriceFactory.cs:" + MeaningSourceLines.FirstContaining(Factory, "public static PriceCalculator"),
                "src/Shop.Reports/MonthlyReport.cs:" + MeaningSourceLines.FirstContaining(Monthly, "var calculator")
            };

            StableSort.Sort(expected, string.CompareOrdinal);

            Assert.Equal(expected, found);

            foreach(var finding in review.Findings)
            {
                Assert.Equal("ARCH001", finding.RuleId);
            }

            Assert.True(HasDomainViolation(review.Findings));

            // the violation that was already there is not the push's, and no rule was left unrun
            Assert.False(HasLegacyFinding(review.Findings));
            Assert.Empty(review.Skipped);
            Assert.False(BuildCoverage.HasUnreviewed(review.Coverage));
            Assert.Equal(_builtUnits, BuildLabels(review.Coverage));

            // both trees are left as they were, and the private copy ends on the tree under review
            Assert.Equal(beforeContents, TreeContents.OutsideBuildOutputs(before));
            Assert.Equal(afterContents, TreeContents.OutsideBuildOutputs(after));
            Assert.Equal("tree-after", snapshots.Moves[snapshots.Moves.Count - 1]);
        }
    }

    private static bool HasDomainViolation(IReadOnlyList<Finding> findings)
    {
        foreach(var finding in findings)
        {
            if(finding.Message.Contains("domain must not use infrastructure", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasLegacyFinding(IReadOnlyList<Finding> findings)
    {
        foreach(var finding in findings)
        {
            if(finding.File.EndsWith("LegacyReport.cs", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static List<string> BuildLabels(IReadOnlyList<Coverage> coverage)
    {
        var labels = new List<string>();

        foreach(var entry in coverage)
        {
            if(entry.Kind == CoverageKind.Build)
                labels.Add(entry.What);
        }

        StableSort.Sort(labels, string.CompareOrdinal);

        return labels;
    }
}