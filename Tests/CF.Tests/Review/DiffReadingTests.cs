using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How what git wrote about a change becomes the lines a review judges: which declarations the change reaches, a diff
/// that holds lines that look like headers, and a file git took for binary that is read again as text.
/// </summary>
public sealed class DiffReadingTests
{
    private static string DocumentedMethod { get; } = """
        /// <summary>
        /// Says it.
        /// </summary>
        public int Documented()
        {
            return 1;
        }
        """;

    private static string UndocumentedMethod { get; } = """
        public int Documented()
        {
            return 1;
        }
        """;

    private static string OtherBad { get; } = """
        public int Other(int y)
        {
            if(y > 0)
            {
                return 1;
            }

            return 0;
        }
        """;

    /// <summary>
    /// Range review reports findings only on declarations reached by the changed lines.
    /// </summary>
    /// <param name="scenario">The declaration reach scenario under test.</param>
    [Theory]
    [InlineData("ContainingTypeHeaderChanges")]
    [InlineData("DocumentationIsDeleted")]
    [InlineData("MethodBodyChangesBesideAnUntouchedSibling")]
    [InlineData("DocumentedMethodIsInsertedAfterABlankLine")]
    public void ReviewReportsOnlyDeclarationsReachedByTheChange(string scenario)
    {
        using(var harness = new ReviewHarness())
        {
            var expected = Arrange(harness, scenario);

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("old", "new"), null);

            // the tree of a range is a commit's: git compares the working folder with it by the repository's own index
            Assert.Equal(TreeOrigin.Commit, Assert.Single(harness.Fake.ComparisonOrigins));
            Assert.Equal(expected, OrderedLocations(result.Findings));
            Assert.Equal(expected.Count == 0 ? ReviewOutcome.Clean : ReviewOutcome.Blocked, result.Outcome);
        }
    }

    /// <summary>
    /// Diff lines inside a hunk that begin with <c>---</c> or <c>+++</c> do not replace the file path or line ranges.
    /// </summary>
    [Fact]
    public void HeaderLikeSourceInsideHunkKeepsItsFileAndRange()
    {
        var diff = string.Join('\n', "diff --git a/src/Foo.cs b/src/Foo.cs", "index 1111111..2222222 100644", "--- a/src/Foo.cs", "+++ b/src/Foo.cs", "@@ -3 +3 @@", "--- an old line that starts with two dashes", "+++ a new line that starts with two pluses", "@@ -10 +10 @@", "-before", "+after", string.Empty);

        var files = UnifiedDiffParser.Parse(diff, CSharpLanguageId);

        var file = Assert.Single(files);

        Assert.Equal("src/Foo.cs", file.Path);
        Assert.Equal(ChangeStatus.Modified, file.Status);
        Assert.Equal(2, file.ChangedLines.Count);
        Assert.Equal(3, file.ChangedLines[0].StartLine);
        Assert.Equal(3, file.ChangedLines[0].EndLine);
        Assert.Equal(10, file.ChangedLines[1].StartLine);
        Assert.Equal(10, file.ChangedLines[1].EndLine);
    }

    /// <summary>
    /// A patch with several hunks gives the new line ranges and the points where lines were removed.
    /// </summary>
    [Fact]
    public void MixedHunksReportNewRangesAndRemovalPoints()
    {
        var diff = """
            diff --git a/src/Foo.cs b/src/Foo.cs
            index 1111111..2222222 100644
            --- a/src/Foo.cs
            +++ b/src/Foo.cs
            @@ -1 +0,0 @@
            -// Obsolete file comment.
            @@ -3,0 +3,2 @@ public sealed class Foo
            +    private int First = 1;
            +    private int Second = 2;
            @@ -10 +11 @@ public sealed class Foo
            -        return 1;
            +        return 2;
            @@ -17,2 +17,0 @@ public sealed class Foo
            -        ResetFirst();
            -        ResetSecond();
            """;

        var files = UnifiedDiffParser.Parse(diff, CSharpLanguageId);

        var ranges = Assert.Single(files).ChangedLines;

        Assert.Equal(4, ranges.Count);
        AssertRange(ranges[0], 0, 0, true);
        AssertRange(ranges[1], 3, 4, false);
        AssertRange(ranges[2], 11, 11, false);
        AssertRange(ranges[3], 17, 17, true);
    }

    /// <summary>
    /// Retrying a binary diff as text preserves a renamed path containing <c>b/</c> and judges only the touched lines.
    /// </summary>
    [Fact]
    public void TextRetryKeepsRenameAndTouchedLines()
    {
        var destination = "src b/Foo.cs";
        var oldText = ReviewSources.Class("Foo", ReviewSources.SignBad);
        var newText = ReviewSources.Class("Foo", ReviewSources.SignBad, OtherBad);

        using(var harness = new ReviewHarness())
        {
            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010), ["old/Foo.cs"] = oldText, ["Foo.cs"] = oldText });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010), [destination] = newText, ["Foo.cs"] = oldText }, "old");
            var diffAnswer = new FixedDiffAnswer(string.Join('\n', "diff --git a/old/Foo.cs b/src b/Foo.cs", "similarity index 90%", "rename from old/Foo.cs", "rename to " + destination, "Binary files a/old/Foo.cs and b/src b/Foo.cs differ", string.Empty));
            var textDiffAnswer = new FixedTextDiffAnswer("diff --git a/old/Foo.cs b/src b/Foo.cs\nsimilarity index 90%\nrename from old/Foo.cs\nrename to " + destination + "\n--- a/old/Foo.cs\n+++ b/" + destination + "\n" + HunksOf(oldText, newText));

            harness.Fake.DiffAnswer = diffAnswer.Answer;
            harness.Fake.TextDiffAnswer = textDiffAnswer.Answer;
            harness.WriteCommitToWorkFolder("new");

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("old", "new"), null);

            var request = Assert.Single(harness.Fake.TextRequests);

            Assert.Equal(new string[] { destination, "old/Foo.cs" }, Assert.Single(request));

            var finding = Assert.Single(result.Findings);

            Assert.Equal("TEAM010", finding.RuleId);
            Assert.Equal(destination, finding.File);
            Assert.Equal(ReviewSources.LineOf(newText, "if(y > 0)"), finding.Line);
        }
    }

    /// <summary>
    /// Of the files git took for binary, only the ones outside the folder left out are read again as text: a file renamed out
    /// of that folder is asked for by both names and judged on its touched lines, and the rule file beside it is still named.
    /// </summary>
    [Fact]
    public void TextRetryAsksOnlyForFilesOutsideTheFolderLeftOut()
    {
        var oldText = ReviewSources.Class("Foo", ReviewSources.SignBad);
        var newText = ReviewSources.Class("Foo", ReviewSources.SignBad, OtherBad);
        var renamed = "diff --git a/src/Gen/Foo.cs b/src/App/Foo.cs\nsimilarity index 90%\nrename from src/Gen/Foo.cs\nrename to src/App/Foo.cs\n";

        using(var harness = new ReviewHarness())
        {
            var settings = "{ \"excludeFolders\": [\"src/Gen\"], \"rules\": [" + ReviewSources.Team010 + "] }\n";

            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Gen/Foo.cs"] = oldText, ["src/Gen/G.cs"] = oldText });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/App/Foo.cs"] = newText, ["src/Gen/G.cs"] = newText }, "old");
            harness.Fake.DiffAnswer = new FixedDiffAnswer(renamed + "Binary files a/src/Gen/Foo.cs and b/src/App/Foo.cs differ\n" + BinaryChangeOf("src/Gen/G.cs") + BinaryChangeOf("src/Gen/.editorconfig") + BinaryChangeOf("src/App/.editorconfig")).Answer;
            harness.Fake.TextDiffAnswer = new FixedTextDiffAnswer(renamed + "--- a/src/Gen/Foo.cs\n+++ b/src/App/Foo.cs\n" + HunksOf(oldText, newText)).Answer;
            harness.WriteCommitToWorkFolder("new");

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("old", "new"), null);

            Assert.Equal(new string[] { "src/App/Foo.cs", "src/Gen/Foo.cs" }, Assert.Single(Assert.Single(harness.Fake.TextRequests)));

            var finding = Assert.Single(result.Findings);

            Assert.Equal("src/App/Foo.cs", finding.File);
            Assert.Equal(ReviewSources.LineOf(newText, "if(y > 0)"), finding.Line);
            Assert.Contains("Rule files changed: src/App/.editorconfig.", result.Summary, StringComparison.Ordinal);
            Assert.Contains("2 files excluded by folder settings.", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A change to nothing but a binary file in a folder left out asks for no text and is clean.
    /// </summary>
    [Fact]
    public void AFolderLeftOutAloneIsNotReadAgainAsText()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = "{ \"excludeFolders\": [\"src/Gen\"], \"rules\": [" + ReviewSources.Team010 + "] }\n";

            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Gen/G.cs"] = ReviewSources.Class("G", ReviewSources.SignOk) });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Gen/G.cs"] = ReviewSources.Class("G", ReviewSources.SignBad) }, "old");
            harness.Fake.DiffAnswer = new FixedDiffAnswer(BinaryChangeOf("src/Gen/G.cs")).Answer;
            harness.WriteCommitToWorkFolder("new");

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("old", "new"), null);

            Assert.Empty(harness.Fake.TextRequests);
            Assert.Equal(ReviewOutcome.Clean, result.Outcome);
            Assert.Empty(result.Coverage);
        }
    }

    private static string BinaryChangeOf(string path)
    {
        return "diff --git a/" + path + " b/" + path + "\nindex 1111111..2222222 100644\nBinary files a/" + path + " and b/" + path + " differ\n";
    }

    private static void AssertRange(LineRange range, int start, int end, bool isRemovalPoint)
    {
        Assert.Equal(start, range.StartLine);
        Assert.Equal(end, range.EndLine);
        Assert.Equal(isRemovalPoint, range.IsRemovalPoint);
    }

    private static string CSharpLanguageId(string path)
    {
        return "csharp";
    }

    private static List<ExpectedFindingLocation> OrderedLocations(IReadOnlyList<Finding> findings)
    {
        var sorted = new List<Finding>(findings);

        StableSort.Sort(sorted, CompareByRuleAndLine);

        var locations = new List<ExpectedFindingLocation>(sorted.Count);

        foreach(var finding in sorted)
        {
            locations.Add(new ExpectedFindingLocation(finding.RuleId, finding.File, finding.Line));
        }

        return locations;
    }

    private static int CompareByRuleAndLine(Finding left, Finding right)
    {
        var byRule = string.CompareOrdinal(left.RuleId, right.RuleId);

        if(byRule != 0)
            return byRule;

        return Nullable.Compare(left.Line, right.Line);
    }

    private static string HunksOf(string oldText, string newText)
    {
        var diff = UnifiedDiffMaker.Between(new Dictionary<string, string>(StringComparer.Ordinal) { ["x"] = oldText }, new Dictionary<string, string>(StringComparer.Ordinal) { ["x"] = newText });
        var span = diff.AsSpan();
        var start = span.IndexOf("@@", StringComparison.Ordinal);

        return span.Slice(start).ToString();
    }

    /// <summary>
    /// Builds the repository of the scenario and returns the findings the change reaches: the rule, the file and the line.
    /// </summary>
    private static List<ExpectedFindingLocation> Arrange(ReviewHarness harness, string scenario)
    {
        if(string.CompareOrdinal(scenario, "ContainingTypeHeaderChanges") == 0)
            return ArrangeHeader(harness);

        if(string.CompareOrdinal(scenario, "DocumentationIsDeleted") == 0)
        {
            AddChange(harness, ReviewSources.Documented, ReviewSources.Class("Doc", DocumentedMethod), ReviewSources.Class("Doc", UndocumentedMethod));
            return new List<ExpectedFindingLocation> { new ExpectedFindingLocation("DOC1", "src/Doc.cs", ReviewSources.LineOf(ReviewSources.Class("Doc", UndocumentedMethod), "public int Documented")) };
        }

        if(string.CompareOrdinal(scenario, "MethodBodyChangesBesideAnUntouchedSibling") == 0)
            return ArrangeBody(harness);

        return ArrangeInsertion(harness);
    }

    private static List<ExpectedFindingLocation> ArrangeHeader(ReviewHarness harness)
    {
        var protectedMethod = """
            /// <summary>
            /// The size.
            /// </summary>
            protected int Size()
            {
                return 1;
            }
            """;
        var before = ReviewSources.ClassWith("public class Box", protectedMethod);
        var after = ReviewSources.ClassWith("internal class Box", protectedMethod);
        var line = ReviewSources.LineOf(after, "protected int Size");

        // the meaning of the header (the class is internal) comes from the real analysis of the C# code, with no build
        harness.Analyses = new List<ICodeAnalysis> { new CSharpCodeAnalysis() };
        AddChange(harness, string.Join(",", ReviewSources.Team011Written, ReviewSources.Team011), before, after);

        return new List<ExpectedFindingLocation>
        {
            new ExpectedFindingLocation("TEAM011", "src/Doc.cs", line),
            new ExpectedFindingLocation("TEAM011S", "src/Doc.cs", line)
        };
    }

    private static List<ExpectedFindingLocation> ArrangeBody(ReviewHarness harness)
    {
        var before = ReviewSources.Class("Wide", MethodReturning("First", 1), MethodReturning("Second", 2));
        var after = ReviewSources.Class("Wide", MethodReturning("First", 11), MethodReturning("Second", 2));

        AddChange(harness, ReviewSources.Documented, before, after);

        return new List<ExpectedFindingLocation> { new ExpectedFindingLocation("DOC1", "src/Doc.cs", ReviewSources.LineOf(after, "public int First")) };
    }

    private static List<ExpectedFindingLocation> ArrangeInsertion(ReviewHarness harness)
    {
        var inserted = """
            /// <summary>
            /// A new method above the old ones.
            /// </summary>
            public int Zero()
            {
                return 0;
            }
            """;
        var before = ReviewSources.Class("Wide", MethodReturning("First", 1), MethodReturning("Second", 2));
        var after = ReviewSources.Class("Wide", inserted, MethodReturning("First", 1), MethodReturning("Second", 2));

        AddChange(harness, ReviewSources.Documented, before, after);

        return new List<ExpectedFindingLocation>();
    }

    private static string MethodReturning(string name, int value)
    {
        return $"public int {name}()\n{{\n    return {value};\n}}";
    }

    private static void AddChange(ReviewHarness harness, string rules, string before, string after)
    {
        var settings = "{ \"rules\": [" + rules + "] }\n";

        harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Doc.cs"] = before });
        harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Doc.cs"] = after }, "old");
        harness.WriteCommitToWorkFolder("new");
    }
}