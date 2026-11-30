using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Toolchain.Support;
using Xunit;
using ReviewResults = CF.Tests.Review.Support.ReviewResults;

namespace CF.Tests.Meaning;

/// <summary>
/// What a review says when the evidence about meaning is missing, and what a review of named files leaves unsaid.
/// </summary>
public sealed class MeaningReviewTests
{
    private static readonly string[] _reportsModule = new string[] { "namespace:Shop.Reports" };
    private static readonly string[] _infrastructureModule = new string[] { "namespace:Shop.Infrastructure" };

    private static readonly string[] _goodSources = new string[] { "Good/Secret.cs", "Good/Report.cs" };
    private static readonly string[] _badSources = new string[] { "Bad/Other.cs" };

    private static string RulesAndLayers()
    {
        return /*lang=json,strict*/ """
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
                    },
                    {
                        "id": "TEAM011",
                        "language": "csharp",
                        "for": "method",
                        "severity": "block",
                        "title": "Only public and private methods inside an internal class",
                        "where": { "containingType": "class", "containingTypeDeclaredAccess": "internal", "isOverride": false },
                        "require": { "declaredAccess": ["public", "private"] }
                    },
                    {
                        "id": "TEAM012",
                        "language": "csharp",
                        "for": "usage",
                        "severity": "block",
                        "title": "Use IClock, not DateTime.Now",
                        "where": { "target": "System.DateTime.Now" },
                        "forbid": true
                    }
                ],
                "structure": {
                    "modules": { "domain": [ "folder:src/Domain/**" ], "infrastructure": [ "folder:src/Infrastructure/**" ] },
                    "directions": { "allow": [ "infrastructure -> domain" ] }
                }
            }
            """;
    }

    private static string LayerSettings()
    {
        return MeaningSettings.Layers(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["reports"] = _reportsModule, ["infrastructure"] = _infrastructureModule },
            "infrastructure -> reports");
    }

    /// <summary>A compiler log without its closing entry leaves the structure review incomplete.</summary>
    [Fact]
    public void MissingClosingEntryMakesStructureReviewIncomplete()
    {
        var good = new FakeProject("Good/Good.csproj", new FakeUnit("net11.0", _goodSources, new List<string>()));
        var bad = new FakeProject("Bad/Bad.csproj", new FakeUnit("net11.0", _badSources, new List<string>()));

        using(var fixture = new FakeBuildFixture(LayerSettings(), good, bad))
        {
            // the project Good breaks a layer direction; the project Bad has facts in its log and no closing entry of the analyzer
            fixture.Dotnet.BuildAnswerFor = new StructureBuildAnswer(fixture.Tree).Answer;

            var review = fixture.Review(ReviewHarness.Changed("Good/Report.cs"), ReviewHarness.Changed("Bad/Other.cs"));

            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            var entry = FailedBuild(review.Coverage);

            Assert.Equal("Bad (net11.0)", entry.What);
            Assert.Contains("closing entry", entry.Reason, StringComparison.Ordinal);
            Assert.True(SkippedLayerRule(review.Skipped));
            Assert.False(ReviewResults.HasFinding(review.Findings, "ARCH001"));
        }
    }

    /// <summary>A file review names unrun rules and gives blocking findings priority.</summary>
    [Fact]
    public void FileReviewNamesUnrunRulesAndPrioritizesBlockingFindings()
    {
        using(var folder = new TestFolder())
        {
            TreeFiles.Write(folder.Path, "commitfence.json", RulesAndLayers());
            TreeFiles.Write(folder.Path, "src/Domain/Clean.cs", "namespace Shop.Domain;\n\npublic class Clean\n{\n    public int Value(int input)\n    {\n        return input;\n    }\n}\n");
            TreeFiles.Write(folder.Path, "src/Domain/Braced.cs", "namespace Shop.Domain;\n\npublic class Braced\n{\n    public int Value(int input)\n    {\n        if(input > 0) { return 1; }\n\n        return 0;\n    }\n}\n");
            var commands = new CommandHarness(folder.Path);

            var clean = commands.Run("review", "--files", "src/Domain/Clean.cs", "--settings", "commitfence.json");
            var braced = commands.Run("review", "--files", "src/Domain/Braced.cs", "--settings", "commitfence.json");

            // nothing found is still not a pass: the layer rule needs the build that a review of named files does not run, and it says so; the rules about what the code means are judged from the file itself
            Assert.Equal(ExitCode.Incomplete, clean.ExitCode);
            Assert.DoesNotContain(" error ", clean.Output, StringComparison.Ordinal);

            foreach(var output in new string[] { clean.Output, braced.Output })
            {
                Assert.DoesNotContain("TEAM011", output, StringComparison.Ordinal);
                Assert.DoesNotContain("TEAM012", output, StringComparison.Ordinal);
                Assert.Contains("not run: ARCH001", output, StringComparison.Ordinal);
            }

            // a finding that blocks outweighs the rules that were not run
            Assert.Equal(ExitCode.Blocked, braced.ExitCode);
            Assert.Contains("Braced.cs(7,9): error TEAM010", braced.Output, StringComparison.Ordinal);
        }
    }

    private static Coverage FailedBuild(IReadOnlyList<Coverage> coverage)
    {
        var matches = new List<Coverage>();

        foreach(var entry in coverage)
        {
            if(entry.Kind == CoverageKind.Build && entry.Status == CoverageStatus.Failed)
                matches.Add(entry);
        }

        return Assert.Single(matches);
    }

    private static bool SkippedLayerRule(IReadOnlyList<string> skipped)
    {
        foreach(var sentence in skipped)
        {
            if(sentence.StartsWith("ARCH001 was not run", StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}