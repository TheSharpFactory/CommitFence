using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Languages.CSharp;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The C# analysis judges one file under review by the team's rules and by its .editorconfig chain, whether the text
/// comes from disk, from the captured working file or from git.
/// </summary>
public sealed class ReviewedStyleTests
{
    private static string Option { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string Id { get; } = "IDE2000";

    private static string TeamRules { get; } = /*lang=json,strict*/ """
        { "rules": [
          { "id": "NAMED", "language": "csharp", "for": "class", "severity": "block", "title": "A class is named like its file", "require": { "isNamedLikeFile": true } },
          { "id": "ORDER", "language": "csharp", "for": "class", "severity": "warn", "title": "A class is Order", "require": { "name": "Order" } }
        ] }
        """;

    private static string Gapped { get; } = "class Invoice\n{\n    int _a;\n\n\n    int _b;\n}\n";
    private static string Clean { get; } = "class Invoice\n{\n    int _a;\n\n    int _b;\n}\n";

    // a statement that lacks its last semicolon: a script can be read so, a file cannot
    private static string Script { get; } = "var count = 1;\n\n\nSystem.Console.WriteLine(count)";

    private static IReadOnlyList<RuleDefinition> NoRules { get; } = Array.Empty<RuleDefinition>();

    /// <summary>
    /// Two folders of one project set the check differently and a third turns it off: each file gets its own, with no team
    /// rule, whatever was prepared before or after it.
    /// </summary>
    [Fact]
    public void EachSourceFileGetsTheSettingOfItsOwnChain()
    {
        using(var folder = new TestFolder())
        {
            var a = Write(folder, "A.cs", Gapped);
            var b = Write(folder, "child/B.cs", Gapped);
            var c = Write(folder, "off/C.cs", Gapped);
            var outer = Config(folder, ".editorconfig", "[*.cs]\n" + Option + " = false\ndotnet_diagnostic.IDE2000.severity = warning\n");
            var strict = Config(folder, "child/.editorconfig", "[*.cs]\ndotnet_diagnostic.IDE2000.severity = error\n");
            var off = Config(folder, "off/.editorconfig", "[*.cs]\n" + Option + " = true\n");
            var review = new CSharpCodeAnalysis().CreateEditorConfigReview(folder.Path);

            review.Prepare(a, new ProjectFileText[] { outer });
            review.Prepare(b, new ProjectFileText[] { outer, strict });
            review.Prepare(c, new ProjectFileText[] { outer, off });

            var inA = Assert.Single(Judge(review, new FileToReview("A.cs", a), NoRules));
            var inB = Assert.Single(Judge(review, new FileToReview("child/B.cs", b), NoRules));

            Assert.Empty(Judge(review, new FileToReview("off/C.cs", c), NoRules));
            Assert.Equal(Id, inA.RuleId);
            Assert.Equal(a, inA.File);
            Assert.Equal(4, inA.Line);
            Assert.Equal(Severity.Warn, inA.Severity);
            Assert.Equal(".editorconfig", inA.ResolvedFileRule.File);
            Assert.Equal(Severity.Block, inB.Severity);
            Assert.Equal("child/.editorconfig", inB.ResolvedFileRule.File);
        }
    }

    /// <summary>
    /// A named file gets the team findings the analysis of the file gives, its name judged, and then the style finding.
    /// </summary>
    [Fact]
    public void ANamedFileKeepsItsTeamFindingsAndAddsTheStyleFinding()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "Order.cs", Gapped);
            var analysis = new CSharpCodeAnalysis();
            var rules = Rules();
            var review = On(folder, path);

            var findings = Judge(review, new FileToReview("Order.cs", path), rules);

            Assert.Equal(Places(analysis.AnalyzeFile(path, null, rules), Id + " 4:1 " + path), Places(findings));
            Assert.Equal(3, findings.Count);
        }
    }

    /// <summary>
    /// The captured text is judged under its path, never what the disk holds there, and also when the file is gone.
    /// </summary>
    [Fact]
    public void ACapturedTextIsJudgedInsteadOfTheDisk()
    {
        using(var folder = new TestFolder())
        {
            var cleanOnDisk = Write(folder, "Order.cs", Clean);
            var gappedOnDisk = Write(folder, "Other.cs", Gapped);
            var gone = Path.Combine(folder.Path, "Gone.cs");
            var rules = Rules();
            var review = On(folder, cleanOnDisk, gappedOnDisk, gone);

            var overClean = Judge(review, new FileToReview("Order.cs", cleanOnDisk) { TextFromWorkingFolder = Gapped }, rules);
            var overGapped = Judge(review, new FileToReview("Other.cs", gappedOnDisk) { TextFromWorkingFolder = Clean }, rules);
            var overNothing = Judge(review, new FileToReview("Gone.cs", gone) { TextFromWorkingFolder = Gapped }, NoRules);

            Assert.Equal(Places(new CSharpCodeAnalysis().AnalyzeFile(cleanOnDisk, Gapped, null, rules), Id + " 4:1 " + cleanOnDisk), Places(overClean));
            Assert.DoesNotContain(overGapped, IsStyle);
            Assert.Equal(gone, Assert.Single(overNothing).File);
        }
    }

    /// <summary>
    /// The text git holds is judged by the team rules as code with no file, and by the .editorconfig chain of its real
    /// path, not by what the working file holds.
    /// </summary>
    [Fact]
    public void ATextFromGitKeepsTheFragmentVerdictAndTakesTheStyleOfItsPath()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "Order.cs", Clean);
            var rules = Rules();
            var review = On(folder, path);

            var findings = review.AnalyzeFile(new FileToReview("Order.cs", path) { TextFromGit = Gapped }, null, rules, out var note);

            Assert.Null(note);
            Assert.Equal(Places(new CSharpCodeAnalysis().AnalyzeFragment(Gapped, null, rules), Id + " 4:1 " + path), Places(findings));
            Assert.Equal(2, findings.Count);
        }
    }

    /// <summary>
    /// Text from git that reads only as a script keeps its team verdict; the style check is skipped and says so.
    /// </summary>
    [Fact]
    public void AScriptFromGitIsNotCheckedForStyleAndSaysSo()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "Order.cs");
            var review = On(folder, path);

            var findings = review.AnalyzeFile(new FileToReview("Order.cs", path) { TextFromGit = Script }, null, Rules(), out var note);

            Assert.Empty(findings);
            Assert.Contains(Id, note, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// With no .editorconfig, or with the check left off, only the team rules speak and there is no note.
    /// </summary>
    [Fact]
    public void WithoutASettingOnlyTheTeamRulesAreJudged()
    {
        using(var folder = new TestFolder())
        {
            var none = Write(folder, "Order.cs", Gapped);
            var allowed = Write(folder, "Allowed.cs", Gapped);
            var review = new CSharpCodeAnalysis().CreateEditorConfigReview(folder.Path);

            review.Prepare(none, Array.Empty<ProjectFileText>());
            review.Prepare(allowed, new ProjectFileText[] { Config(folder, ".editorconfig", "[*.cs]\n" + Option + " = true:warning\n") });

            Assert.DoesNotContain(Judge(review, new FileToReview("Order.cs", none), Rules()), IsStyle);
            Assert.DoesNotContain(Judge(review, new FileToReview("Allowed.cs", allowed), Rules()), IsStyle);
            Assert.Empty(review.AnalyzeFile(new FileToReview("Order.cs", none) { TextFromGit = Script }, null, NoRules, out var note));
            Assert.Null(note);
        }
    }

    /// <summary>
    /// A misspelled value names its file relative to the repository, and the source file is still judged by the team rules.
    /// </summary>
    [Fact]
    public void AnUnreadableSettingIsRefusedByItsPathInTheRepository()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "child/Order.cs", Gapped);
            var configs = new ProjectFileText[] { Config(folder, "child/.editorconfig", "[*.cs]\n" + Option + " = flase:warning\n") };
            var review = new CSharpCodeAnalysis().CreateEditorConfigReview(folder.Path);

            var refused = Assert.Throws<AnalysisNotReadyException>(new PrepareCall(review, path, configs).Run);

            Assert.StartsWith("child/.editorconfig, line 2: ", refused.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(folder.Path, refused.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(Judge(review, new FileToReview("child/Order.cs", path), Rules()), IsStyle);
        }
    }

    private static IReadOnlyList<RuleDefinition> Rules()
    {
        return RulesFixture.Parse(TeamRules).ActiveRules;
    }

    private static bool IsStyle(Finding finding)
    {
        return finding.Source == FindingSource.EditorConfig;
    }

    // a review with the check on, as a warning, for each of the source files
    private static IEditorConfigReview On(TestFolder folder, params string[] sources)
    {
        var configs = new ProjectFileText[] { Config(folder, ".editorconfig", "[*.cs]\n" + Option + " = false:warning\n") };
        var review = new CSharpCodeAnalysis().CreateEditorConfigReview(folder.Path);

        foreach(var source in sources)
        {
            review.Prepare(source, configs);
        }

        return review;
    }

    private static IReadOnlyList<Finding> Judge(IEditorConfigReview review, FileToReview file, IReadOnlyList<RuleDefinition> rules)
    {
        return review.AnalyzeFile(file, null, rules, out _);
    }

    private static List<string> Places(IReadOnlyList<Finding> findings)
    {
        var places = new List<string>();

        foreach(var finding in findings)
        {
            places.Add(finding.RuleId + " " + finding.Line + ":" + finding.Column + " " + finding.File);
        }

        return places;
    }

    private static List<string> Places(IReadOnlyList<Finding> team, string style)
    {
        var places = Places(team);

        places.Add(style);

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

    /// <summary>
    /// One call of <see cref="IEditorConfigReview.Prepare" />, kept to be made later.
    /// </summary>
    private sealed class PrepareCall
    {
        private readonly IEditorConfigReview _review;
        private readonly string _path;
        private readonly IReadOnlyList<ProjectFileText> _configs;

        public PrepareCall(IEditorConfigReview review, string path, IReadOnlyList<ProjectFileText> configs)
        {
            _review = review;
            _path = path;
            _configs = configs;
        }

        public void Run()
        {
            _review.Prepare(_path, _configs);
        }
    }
}