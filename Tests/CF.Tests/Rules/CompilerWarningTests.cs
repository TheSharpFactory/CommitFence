using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Meaning.Support;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks the compiler-warning artifact type, its SARIF extraction, deduplication, kept answers, and 1.0.0.7 behavior.
/// </summary>
public sealed class CompilerWarningTests
{
    private static string OneZeroZeroSevenRules { get; } = /*lang=json,strict*/ """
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
        """;

    private static string CompilerWarningRule { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "CR25-4",
                    "language": "csharp",
                    "for": "compiler-warning",
                    "severity": "block",
                    "title": "No CS0162, CS0168, or CS0219 warnings",
                    "where": { "id": ["CS0162", "CS0168", "CS0219"] },
                    "forbid": true
                }
            ]
        }
        """;

    /// <summary>A compiler-warning rule with no conditions is not run without a build and needs 1.0.0.8.</summary>
    [Fact]
    public void UnconditionalCompilerWarningRuleIsNotRunWithoutBuildAndNeedsVersion1008()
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
                        }
                    ]
                }
                """);
            TreeFiles.Write(folder.Path, "src/Sample.cs", "namespace Sample;\n\npublic sealed class Sample\n{\n}\n");
            var commands = new CommandHarness(folder.Path);

            var result = commands.Run("review", "--files", "src/Sample.cs", "--settings", "commitfence.json");

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            Assert.Contains("not run: W1", result.Output, StringComparison.Ordinal);
        }

        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {

            var added = fixture.Commands.Run("rules", "add", "W1", "--for", "compiler-warning", "--title", "No compiler warnings", "--forbid");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }

    /// <summary>Compiler warnings extract id, message, and clamped span, and skip suppressed, external, and unplaced results.</summary>
    [Fact]
    public void ExtractsCompilerWarningsAndSkipsSuppressedExternalAndUnplaced()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var inTree = Path.Combine(tree, "src", "Sample.cs");
            var outsideTree = Path.Combine(folder.Path, "packages", "Generated.cs");
            var inTreeUri = new Uri(inTree).AbsoluteUri;
            var outsideUri = new Uri(outsideTree).AbsoluteUri;
            var json = $$"""
            {
                "version": "2.1.0",
                "runs": [
                    {
                        "results": [
                            {
                                "ruleId": "CS0219",
                                "level": "warning",
                                "message": { "text": "The variable 'unused' is assigned but its value is never used" },
                                "locations": [
                                    {
                                        "physicalLocation": {
                                            "artifactLocation": { "uri": "{{inTreeUri}}" },
                                            "region": { "startLine": 12, "startColumn": 0, "endLine": 0, "endColumn": 0 }
                                        }
                                    }
                                ]
                            },
                            {
                                "ruleId": "CS0162",
                                "level": "warning",
                                "message": { "text": "Unreachable code detected" },
                                "locations": [
                                    {
                                        "physicalLocation": {
                                            "artifactLocation": { "uri": "{{inTreeUri}}" },
                                            "region": { "startLine": 20, "startColumn": 9, "endLine": 20, "endColumn": 15 }
                                        }
                                    }
                                ],
                                "suppressions": [ { "kind": "inSource" } ]
                            },
                            {
                                "ruleId": "CS0168",
                                "level": "warning",
                                "message": { "text": "Package generated warning" },
                                "locations": [
                                    {
                                        "physicalLocation": {
                                            "artifactLocation": { "uri": "{{outsideUri}}" },
                                            "region": { "startLine": 3, "startColumn": 5, "endLine": 3, "endColumn": 6 }
                                        }
                                    }
                                ]
                            },
                            {
                                "ruleId": "CS0168",
                                "level": "warning",
                                "message": { "text": "No location" }
                            },
                            {
                                "ruleId": "CS0168",
                                "level": "warning",
                                "message": { "text": "Zero line" },
                                "locations": [
                                    {
                                        "physicalLocation": {
                                            "artifactLocation": { "uri": "{{inTreeUri}}" },
                                            "region": { "startLine": 0, "startColumn": 1, "endLine": 0, "endColumn": 1 }
                                        }
                                    }
                                ]
                            },
                            {
                                "ruleId": "IDE0044",
                                "level": "warning",
                                "message": { "text": "Make field readonly" },
                                "locations": [
                                    {
                                        "physicalLocation": {
                                            "artifactLocation": { "uri": "{{inTreeUri}}" },
                                            "region": { "startLine": 4, "startColumn": 5, "endLine": 4, "endColumn": 10 }
                                        }
                                    }
                                ]
                            },
                            {
                                "ruleId": "CS0103",
                                "level": "error",
                                "message": { "text": "Missing name" },
                                "locations": [
                                    {
                                        "physicalLocation": {
                                            "artifactLocation": { "uri": "{{inTreeUri}}" },
                                            "region": { "startLine": 5, "startColumn": 5, "endLine": 5, "endColumn": 10 }
                                        }
                                    }
                                ]
                            }
                        ]
                    }
                ]
            }
            """;

            var log = JsonSerializer.Deserialize(json, SarifJsonContext.Default.SarifLogDto);

            Assert.NotNull(log);
            Assert.NotNull(log.Runs);
            var warnings = new SarifFindingBuilder(tree, new SystemFileSystem()).ReadCompilerWarnings(log.Runs[0]);

            var warning = Assert.Single(warnings);

            Assert.Equal("src/Sample.cs", warning.File);
            Assert.Equal("CS0219", warning.Id);
            Assert.Equal("The variable 'unused' is assigned but its value is never used", warning.Message);
            Assert.Equal(12, warning.Span.StartLine);
            Assert.Equal(1, warning.Span.StartColumn);
            Assert.Equal(12, warning.Span.EndLine);
            Assert.Equal(1, warning.Span.EndColumn);

            var unit = new UnitFacts
            {
                PartKey = "App.csproj|net11.0",
                FactLines = Array.Empty<string>(),
                ClosingLine = string.Empty,
                Declarations = Array.Empty<MeaningDeclaration>(),
                Uses = Array.Empty<MeaningUse>(),
                CompilerWarnings = warnings
            };
            var answers = MeaningAnswerBuilder.Build(new UnitFacts[] { unit }, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
            var codeFile = new CodeFile("src/Sample.cs", "csharp", "namespace Sample;\n");
            var artifacts = new MeaningApplier(new MeaningIndex(answers)).Apply(codeFile, Array.Empty<Artifact>());

            var artifact = Assert.Single(artifacts);

            Assert.Equal("compiler-warning", artifact.Type);
            var idProperty = artifact.FindProperty("id");
            var messageProperty = artifact.FindProperty("message");

            Assert.NotNull(idProperty);
            Assert.NotNull(messageProperty);
            Assert.Equal("CS0219", idProperty.Value.Text);
            Assert.Equal("The variable 'unused' is assigned but its value is never used", messageProperty.Value.Text);
        }
    }

    /// <summary>The same warning across two target frameworks or projects produces one compiler-warning artifact.</summary>
    [Fact]
    public void IdenticalWarningAcrossTwoUnitsProducesOneArtifact()
    {
        var span = new SourceSpan(7, 9, 7, 15);
        var first = new UnitFacts
        {
            PartKey = "App.csproj|net9.0",
            FactLines = Array.Empty<string>(),
            ClosingLine = string.Empty,
            Declarations = Array.Empty<MeaningDeclaration>(),
            Uses = Array.Empty<MeaningUse>(),
            CompilerWarnings = new CompilerWarningFact[] { new CompilerWarningFact("src/Sample.cs", span, "CS0162", "Unreachable code detected") }
        };

        var second = new UnitFacts
        {
            PartKey = "App.csproj|net11.0",
            FactLines = Array.Empty<string>(),
            ClosingLine = string.Empty,
            Declarations = Array.Empty<MeaningDeclaration>(),
            Uses = Array.Empty<MeaningUse>(),
            CompilerWarnings = new CompilerWarningFact[] { new CompilerWarningFact("src/Sample.cs", span, "CS0162", "Unreachable code detected") }
        };

        var answers = MeaningAnswerBuilder.Build(new UnitFacts[] { first, second }, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
        var codeFile = new CodeFile("src/Sample.cs", "csharp", "namespace Sample;\n");
        var artifacts = new MeaningApplier(new MeaningIndex(answers)).Apply(codeFile, Array.Empty<Artifact>());

        var artifact = Assert.Single(artifacts);

        Assert.Equal("compiler-warning", artifact.Type);
        var idProperty = artifact.FindProperty("id");

        Assert.NotNull(idProperty);
        Assert.Equal("CS0162", idProperty.Value.Text);
    }

    /// <summary>1.0.0.7 rules keep plain CS0219 warnings; a compiler-warning rule replaces the plain warning with one blocking finding.</summary>
    [Fact]
    public void OnePointZeroSevenRulesKeepPlainWarningAndCompilerWarningRuleReplacesIt()
    {
        using(var folder = new LinkedFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "App/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
            </Project>
            """);
            TreeFiles.Write(tree, "App/Sample.cs", """
            namespace App;

            public sealed class Sample
            {
                public static int Run()
                {
                    var unused = 1;
                    return 42;
                }
            }
            """);
            TreeFiles.Write(tree, "commitfence.json", OneZeroZeroSevenRules);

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
                Path = "App/Sample.cs",
                Language = "csharp",
                Status = ChangeStatus.Added,
                ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
            }
        };

            var legacyReview = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Passed, legacyReview.ExitCode);
            Assert.Equal(ReviewOutcome.Warned, legacyReview.Outcome);
            var legacyFinding = Assert.Single(legacyReview.Findings);

            Assert.Equal("CS0219", legacyFinding.RuleId);
            Assert.Equal(Severity.Warn, legacyFinding.Severity);

            TreeFiles.Write(tree, "commitfence.json", CompilerWarningRule);

            var blockedReview = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Blocked, blockedReview.ExitCode);
            Assert.Equal(ReviewOutcome.Blocked, blockedReview.Outcome);
            var ruleFinding = Assert.Single(blockedReview.Findings);

            Assert.Equal("CR25-4", ruleFinding.RuleId);
            Assert.Equal(Severity.Block, ruleFinding.Severity);
            Assert.Equal("App/Sample.cs", ruleFinding.File);
            Assert.Equal(7, ruleFinding.Line);

            TreeFiles.Write(tree, "App/Sample.cs", """
            namespace App;

            public sealed class Sample
            {
                public static int Run()
                {
                    #pragma warning disable CS0219
                    var unused = 1;
                    #pragma warning restore CS0219
                    return 42;
                }
            }
            """);

            var suppressedReview = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Passed, suppressedReview.ExitCode);
            Assert.Equal(ReviewOutcome.Clean, suppressedReview.Outcome);
            Assert.Empty(suppressedReview.Findings);
        }
    }

    /// <summary>Kept answers round-trip warnings (writing [] when empty) and treat a kept file without warnings as a miss.</summary>
    [Fact]
    public void KeptAnswersRoundTripWarningsAndMissWhenWarningsListIsMissing()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var data = Path.Combine(folder.Path, "data");

            Directory.CreateDirectory(tree);
            Directory.CreateDirectory(data);

            var fileSystem = new SystemFileSystem();
            var kept = new KeptAnswers(fileSystem, new TestDataFolder(data));
            var part = "App/App.csproj|net11.0";
            var closing = SarifLogText.ClosingMessage("App", 0);

            var emptyUnit = new UnitFacts
            {
                PartKey = part,
                FactLines = Array.Empty<string>(),
                ClosingLine = closing,
                Declarations = Array.Empty<MeaningDeclaration>(),
                Uses = Array.Empty<MeaningUse>()
            };

            kept.Save("empty-key", tree, new UnitFacts[] { emptyUnit });
            var emptyJson = KeptFiles.ReadJson(KeptFiles.FileOf(data, tree, "empty-key"));

            Assert.Contains("\"warnings\":[]", emptyJson, StringComparison.Ordinal);

            var reloadedEmpty = kept.Find("empty-key", tree, new string[] { part });

            Assert.NotNull(reloadedEmpty);
            Assert.Empty(reloadedEmpty[0].CompilerWarnings);

            var warnedUnit = new UnitFacts
            {
                PartKey = part,
                FactLines = Array.Empty<string>(),
                ClosingLine = closing,
                Declarations = Array.Empty<MeaningDeclaration>(),
                Uses = Array.Empty<MeaningUse>(),
                CompilerWarnings = new CompilerWarningFact[] { new CompilerWarningFact("App/Sample.cs", new SourceSpan(5, 9, 5, 19), "CS0162", "Unreachable code detected") }
            };

            kept.Save("warned-key", tree, new UnitFacts[] { warnedUnit });

            var reloadedWarned = kept.Find("warned-key", tree, new string[] { part });

            Assert.NotNull(reloadedWarned);
            var restored = Assert.Single(reloadedWarned[0].CompilerWarnings);

            Assert.Equal("App/Sample.cs", restored.File);
            Assert.Equal(5, restored.Span.StartLine);
            Assert.Equal(9, restored.Span.StartColumn);
            Assert.Equal(5, restored.Span.EndLine);
            Assert.Equal(19, restored.Span.EndColumn);
            Assert.Equal("CS0162", restored.Id);
            Assert.Equal("Unreachable code detected", restored.Message);

            // An older kept file without the warnings list must be treated as a cache miss, not zero warnings.
            var legacyFile = new KeptFileDto
            {
                TreeFolder = tree,
                Parts = new List<KeptPartDto>
            {
                new KeptPartDto
                {
                    Part = part,
                    Facts = new List<string>(),
                    Closing = closing,
                    Warnings = null
                }
            }
            };

            KeptFiles.WriteJson(KeptFiles.FileOf(data, tree, "legacy-key"), JsonSerializer.Serialize(legacyFile, KeptJsonContext.Default.KeptFileDto));

            Assert.Null(kept.Find("legacy-key", tree, new string[] { part }));
        }
    }
}