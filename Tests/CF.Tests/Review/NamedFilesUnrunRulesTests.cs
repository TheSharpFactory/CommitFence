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

    /// <summary>A file review lists no rule it cannot judge from one file, and gives blocking findings priority.</summary>
    [Fact]
    public void FileReviewDoesNotListRulesItCannotJudgeAndPrioritizesBlockingFindings()
    {
        using(var folder = new TestFolder())
        {
            TreeFiles.Write(folder.Path, "commitfence.json", RulesAndLayers());
            TreeFiles.Write(folder.Path, "src/Domain/Clean.cs", "namespace Shop.Domain;\n\npublic class Clean\n{\n    public int Value(int input)\n    {\n        return input;\n    }\n}\n");
            TreeFiles.Write(folder.Path, "src/Domain/Braced.cs", "namespace Shop.Domain;\n\npublic class Braced\n{\n    public int Value(int input)\n    {\n        if(input > 0) { return 1; }\n\n        return 0;\n    }\n}\n");
            var commands = new CommandHarness(folder.Path);

            var clean = commands.Run("review", "--files", "src/Domain/Clean.cs", "--settings", "commitfence.json");
            var braced = commands.Run("review", "--files", "src/Domain/Braced.cs", "--settings", "commitfence.json");

            // the layer rule cannot be judged from one file: it is not listed, and the review of a clean file passes
            Assert.Equal(ExitCode.Passed, clean.ExitCode);
            Assert.DoesNotContain(" error ", clean.Output, StringComparison.Ordinal);

            foreach(var output in new string[] { clean.Output, braced.Output })
            {
                Assert.DoesNotContain("TEAM011", output, StringComparison.Ordinal);
                Assert.DoesNotContain("TEAM012", output, StringComparison.Ordinal);
                Assert.DoesNotContain("ARCH001", output, StringComparison.Ordinal);
                Assert.DoesNotContain("not run:", output, StringComparison.Ordinal);
            }

            // a finding that blocks outweighs the rules that were not run
            Assert.Equal(ExitCode.Blocked, braced.ExitCode);
            Assert.Contains("Braced.cs(7,9): error TEAM010", braced.Output, StringComparison.Ordinal);
        }
    }
    /// <summary>
    /// A clean named file passes under settings that hold a rule on compiler warnings, a rule on a project file and a rule that
    /// asks whether a const field is needed as a constant: the review does not judge them from one file, and says nothing
    /// about them or about a build.
    /// </summary>
    [Fact]
    public void CleanFilePassesAndSaysNothingOfTheRulesItCannotJudge()
    {
        using(var folder = new TestFolder())
        {
            TreeFiles.Write(folder.Path, "commitfence.json", /*lang=json,strict*/ """
                {
                    "rules": [
                        {
                            "id": "W1",
                            "language": "csharp",
                            "for": "compiler-warning",
                            "severity": "block",
                            "title": "No compiler warnings",
                            "forbid": true
                        },
                        {
                            "id": "P1",
                            "language": "csharp",
                            "for": "project",
                            "severity": "block",
                            "title": "Projects use Microsoft.NET.Sdk",
                            "require": { "sdk": "Microsoft.NET.Sdk" }
                        },
                        {
                            "id": "CR19-1",
                            "language": "csharp",
                            "for": "field",
                            "severity": "block",
                            "title": "A static get-only property instead of const, unless the language needs a constant",
                            "where": { "isConst": true, "neededAsConstant": false },
                            "forbid": true
                        }
                    ]
                }
                """);
            TreeFiles.Write(folder.Path, "src/Sample.cs", "namespace Sample;\n\npublic sealed class Sample\n{\n    public int Value(int input)\n    {\n        return input;\n    }\n}\n");
            var commands = new CommandHarness(folder.Path);

            var result = commands.Run("review", "--files", "src/Sample.cs", "--settings", "commitfence.json");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.DoesNotContain("not run", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("build", result.Output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("left out", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("was not run", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("incomplete", result.Output, StringComparison.OrdinalIgnoreCase);
        }
    }
}