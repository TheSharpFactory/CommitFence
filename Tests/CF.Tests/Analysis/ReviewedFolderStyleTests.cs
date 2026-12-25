using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The C# review of a whole folder gives the files it was told have a style check on their style findings, beside the
/// findings of the team's rules, from the one reading of the folder.
/// </summary>
public sealed class ReviewedFolderStyleTests
{
    private static string On { get; } = "[*.cs]\ndotnet_style_allow_multiple_blank_lines_experimental = false:warning\n";

    // how the note about lambdas whose type the files do not tell starts
    private static string LambdasLeftOut { get; } = "Some lambdas were left out of the check of their body style (IDE0053)";

    private static string NoClass { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "NC", "language": "csharp", "for": "class", "severity": "block", "title": "Every class breaks this", "require": { "name": "Nothing" } } ] }
        """;

    /// <summary>
    /// Code of two projects with different global usings and code with no project, so the files are read in three groups:
    /// each file with a check on gets the setting of its own chain after its rule findings, in the order of the paths. A
    /// file that was not prepared, one that is generated, one with the check off and one in a folder left out get none.
    /// </summary>
    [Fact]
    public void EachPreparedFileGetsItsStyleFindingAfterItsRuleFindingsInPathOrder()
    {
        using(var folder = new TestFolder())
        {
            var outer = Config(folder, ".editorconfig", On);
            var strict = Config(folder, "lib/strict/.editorconfig", "[*.cs]\ndotnet_diagnostic.IDE2000.severity = error\n");
            var off = Config(folder, "lib/off/.editorconfig", "[*.cs]\ndotnet_style_allow_multiple_blank_lines_experimental = true\n");
            var made = Config(folder, "lib/made/.editorconfig", "[*.cs]\ngenerated_code = true\n");
            var review = new CSharpCodeAnalysis().CreateEditorConfigReview(folder.Path);

            Write(folder, "app/App.csproj", ProjectUsing("System.Text"));
            Write(folder, "lib/Lib.csproj", ProjectUsing("System.Net"));
            Write(folder, "lib/Unprepared.cs", Gapped("Unprepared"));
            review.Prepare(Write(folder, "Loose.cs", Gapped("Loose")), new ProjectFileText[] { outer });
            review.Prepare(Write(folder, "app/Order.cs", Gapped("Order")), new ProjectFileText[] { outer });
            review.Prepare(Write(folder, "lib/Item.cs", Gapped("Item")), new ProjectFileText[] { outer });
            review.Prepare(Write(folder, "lib/made/Made.cs", Gapped("Made")), new ProjectFileText[] { outer, made });
            review.Prepare(Write(folder, "lib/off/Kept.cs", Gapped("Kept")), new ProjectFileText[] { outer, off });
            review.Prepare(Write(folder, "lib/strict/Deep.cs", Gapped("Deep")), new ProjectFileText[] { outer, strict });
            review.Prepare(Write(folder, "lib/out/Left.cs", Gapped("Left")), new ProjectFileText[] { outer });

            var rules = RulesFixture.Parse(NoClass).ActiveRules;
            var project = new ProjectContext(null, null, null, null).WithExclusions(new FolderExclusions(folder.Path, new string[] { "lib/out" }));

            var reviewed = review.AnalyzeFolder(folder.Path, project, null, rules);
            var plain = new CSharpCodeAnalysis().AnalyzeFolder(folder.Path, project, null, rules);

            var expected = new string[]
            {
                "Loose.cs NC 4 Block", "Loose.cs IDE2000 2 Warn",
                "app/Order.cs NC 4 Block", "app/Order.cs IDE2000 2 Warn",
                "lib/Item.cs NC 4 Block", "lib/Item.cs IDE2000 2 Warn",
                "lib/Unprepared.cs NC 4 Block",
                "lib/made/Made.cs NC 4 Block",
                "lib/off/Kept.cs NC 4 Block",
                "lib/strict/Deep.cs NC 4 Block", "lib/strict/Deep.cs IDE2000 2 Block"
            };

            Assert.Equal(expected, Places(folder, reviewed.Findings));
            Assert.Equal("lib/strict/.editorconfig", reviewed.Findings[reviewed.Findings.Count - 1].ResolvedFileRule.File);
            Assert.Equal(plain.FilesRead, reviewed.FilesRead);
            Assert.Equal(7, plain.Findings.Count);
            Assert.Equal(plain.Notes.Count, reviewed.Notes.Count);
        }
    }

    /// <summary>
    /// A file prepared under another spelling of its case is the same file on Windows and another file elsewhere; the
    /// finding names it as the folder spells it, and its rule is found under the prepared spelling too.
    /// </summary>
    [Fact]
    public void APreparedPathIsMatchedAsTheFileSystemComparesPaths()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "Src/Order.cs", Gapped("Order"));
            var review = new CSharpCodeAnalysis().CreateEditorConfigReview(folder.Path);

            review.Prepare(Path.GetFullPath("src/ORDER.cs", folder.Path), new ProjectFileText[] { Config(folder, ".editorconfig", On) });

            var findings = review.AnalyzeFolder(folder.Path, null, null, Array.Empty<RuleDefinition>()).Findings;

            if(OperatingSystem.IsWindows())
            {
                var finding = Assert.Single(findings);

                Assert.Equal(path, finding.File);
                Assert.NotNull(finding.ResolvedFileRule.ForPath("src/ORDER.cs"));
                Assert.Null(finding.ResolvedFileRule.ForPath("src/Other.cs"));
            }
            else
            {
                Assert.Empty(findings);
            }
        }
    }

    /// <summary>
    /// A folder read as a whole says once, for no file in particular, that lambdas of two files were left out. Both files
    /// keep their other findings and count as reviewed.
    /// </summary>
    [Fact]
    public void LambdasLeftOutOfAWholeFolderAreSaidOnceAndFailNoFile()
    {
        using(var harness = UnresolvedHarness())
        {
            var result = ReviewAll(harness);

            Assert.Equal(new string[] { "A.cs IDE2000 6 Warn", "B.cs IDE2000 6 Warn" }, PlacesIn(result));
            Assert.Equal(new string[] { "Reviewed A.cs", "Reviewed B.cs" }, CoverageOf(result));
            Assert.Equal(ReviewOutcome.Warned, result.Outcome);
            AssertSaidOnce(LambdasLeftOut, result.Summary);
            Assert.DoesNotContain(".cs", result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("one at a time", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A file that does not parse makes the folder's files be judged one at a time: the lambdas left out are still said
    /// once, and only the broken file fails.
    /// </summary>
    [Fact]
    public void LambdasLeftOutOfFilesJudgedOneAtATimeAreSaidOnce()
    {
        using(var harness = UnresolvedHarness())
        {
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "Broken.cs"), "class Broken {\n");

            var result = ReviewAll(harness);

            Assert.Equal(new string[] { "A.cs IDE2000 6 Warn", "B.cs IDE2000 6 Warn" }, PlacesIn(result));
            Assert.Equal(new string[] { "Failed Broken.cs", "Reviewed A.cs", "Reviewed B.cs" }, CoverageOf(result));
            Assert.Equal(ReviewOutcome.Incomplete, result.Outcome);
            AssertSaidOnce("judged one at a time", result.Summary);
            AssertSaidOnce(LambdasLeftOut, result.Summary);
        }
    }

    // a repository with no team rule and two files that each hold a lambda of unknown type and a gap
    private static ReviewHarness UnresolvedHarness()
    {
        var harness = new ReviewHarness();

        harness.UseCSharp();
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings());
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, ".editorconfig"), On + "csharp_style_expression_bodied_lambdas = true:warning\n");
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "A.cs"), Unresolved("A"));
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "B.cs"), Unresolved("B"));

        return harness;
    }

    // the review of the whole repository, once every file of the folder is in its last commit
    private static ReviewResult ReviewAll(ReviewHarness harness)
    {
        harness.CommitFolder("head");
        harness.Fake.Name("HEAD", "head");

        return harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForWholeFolder(string.Empty), null);
    }

    // a lambda given to a method that no file of the review declares, then two blank lines from line 6
    private static string Unresolved(string name)
    {
        return "class " + name + "\n{\n    void M()\n    {\n        Missing.Take(() => { M(); });\n\n\n        M();\n    }\n}\n";
    }

    private static void AssertSaidOnce(string words, string summary)
    {
        var first = summary.AsSpan().IndexOf(words.AsSpan());

        Assert.True(first >= 0, "Not said: " + summary);
        Assert.Equal(first, summary.AsSpan().LastIndexOf(words.AsSpan()));
    }

    private static List<string> CoverageOf(ReviewResult result)
    {
        var entries = new List<string>();

        foreach(var entry in result.Coverage)
        {
            entries.Add(entry.Status + " " + entry.What);
        }

        entries.Sort(string.CompareOrdinal);

        return entries;
    }

    private static List<string> PlacesIn(ReviewResult result)
    {
        var places = new List<string>();

        foreach(var finding in result.Findings)
        {
            places.Add(finding.File + " " + finding.RuleId + " " + finding.Line + " " + finding.Severity);
        }

        places.Sort(string.CompareOrdinal);

        return places;
    }

    // two blank lines from line 2, then the class on line 4
    private static string Gapped(string name)
    {
        return "// " + name + "\n\n\nclass " + name + "\n{\n}\n";
    }

    private static string ProjectUsing(string name)
    {
        return "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><Using Include=\"" + name + "\" /></ItemGroup></Project>";
    }

    private static List<string> Places(TestFolder folder, IReadOnlyList<Finding> findings)
    {
        var places = new List<string>();

        foreach(var finding in findings)
        {
            var file = Path.GetRelativePath(folder.Path, finding.File).Replace('\\', '/');

            places.Add(file + " " + finding.RuleId + " " + finding.Line + " " + finding.Severity);
        }

        return places;
    }

    private static ProjectFileText Config(TestFolder folder, string name, string text)
    {
        return new ProjectFileText(Path.GetFullPath(name, folder.Path), text);
    }

    private static string Write(TestFolder folder, string name, string text)
    {
        var path = Path.GetFullPath(name, folder.Path);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);

        return path;
    }
}