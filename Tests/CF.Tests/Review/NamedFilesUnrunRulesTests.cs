using System;
using CF.Core.Review;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// What a review of named files leaves unsaid.
/// </summary>
public sealed class NamedFilesUnrunRulesTests
{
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
}