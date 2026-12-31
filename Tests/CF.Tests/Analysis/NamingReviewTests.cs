using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The review of a file and of a folder reports the names that break the naming rules of their .editorconfig files. All the
/// rules report as IDE1006, and each finding still tells which of them it is about.
/// </summary>
public sealed class NamingReviewTests
{
    private static string BlankLines { get; } = "dotnet_style_allow_multiple_blank_lines_experimental = false:warning\n";

    private static string ArrowLambdas { get; } = "csharp_style_expression_bodied_lambdas = true:warning\n";

    /// <summary>A field on line 3, methods on lines 4 and 5, and two blank lines from line 8.</summary>
    private static string Order { get; } = """
        public class Order
        {
            private int Total;
            public void run() { }
            public void stop()
            {
                run();


                run();
            }
        }

        """;

    /// <summary>
    /// Two rules from two files, one of them broken twice: the findings are in the order of the file among those of another
    /// check, each with the lines and the severity of its own rule. A folder gives the same as the file alone.
    /// </summary>
    [Fact]
    public void EachNameIsReportedUnderTheRuleItBreaks()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "child/Order.cs", Order);
            var outer = Config(folder, ".editorconfig", BlankLines + Rule("Methods", "warning", "method", "pascal_case"));
            var inner = Config(folder, "child/.editorconfig", Rule("fields", "error", "field", "camel_case") + "dotnet_naming_style.fields.required_prefix = _\n");
            var review = Prepared(folder, new ProjectFileText[] { outer, inner }, path);

            var findings = Judge(review, path);

            var expected = new string[]
            {
                "3:17 IDE1006 Block error The name 'Total' does not follow the naming rule 'fields': camel case, prefix '_'.",
                "4:17 IDE1006 Warn warning The name 'run' does not follow the naming rule 'Methods': Pascal case.",
                "5:17 IDE1006 Warn warning The name 'stop' does not follow the naming rule 'Methods': Pascal case.",
                "8:1 IDE2000 Warn warning Avoid multiple blank lines."
            };

            Assert.Equal(expected, Told(findings));
            Assert.Equal(expected, Told(JudgeFolder(review, folder)));
            Assert.Equal(
                "Naming rule violation; child/.editorconfig:4 dotnet_naming_rule.fields.style; child/.editorconfig:2 dotnet_naming_rule.fields.severity",
                Origin(findings[0].ResolvedFileRule));
            Assert.Equal(
                "Naming rule violation; .editorconfig:5 dotnet_naming_rule.Methods.style; .editorconfig:3 dotnet_naming_rule.Methods.severity",
                Origin(findings[1].ResolvedFileRule));
            Assert.Same(findings[1].ResolvedFileRule, findings[2].ResolvedFileRule);
            Assert.Equal(path, findings[0].File);
            Assert.Equal(FindingSource.EditorConfig, findings[0].Source);
            Assert.Empty(review.Notes);
        }
    }

    /// <summary>
    /// The rule for methods alone is the one used for them, so turning it off leaves them out although the wider rule would
    /// report them. The line for the whole ID decides the severity of the wider rule and brings nothing back.
    /// </summary>
    [Fact]
    public void ARuleTurnedOffIsNotReplacedByAWiderOne()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "child/Order.cs", Order);
            var outer = Config(folder, ".editorconfig", Rule("wide", "suggestion", "method, field", "all_upper") + Rule("methods", "none", "method", "pascal_case"));
            var inner = Config(folder, "child/.editorconfig", "dotnet_diagnostic.IDE1006.severity = error\n");

            var finding = Assert.Single(Judge(Prepared(folder, new ProjectFileText[] { outer, inner }, path), path));

            Assert.Equal("3:17 IDE1006 Block error The name 'Total' does not follow the naming rule 'wide': all upper case.", Told(finding));
            Assert.Equal(
                "Naming rule violation; .editorconfig:4 dotnet_naming_rule.wide.style; child/.editorconfig:2 dotnet_diagnostic.IDE1006.severity",
                Origin(finding.ResolvedFileRule));
        }
    }

    /// <summary>
    /// The strictness of a review changes each finding and the rule shown beside it by the word of that rule.
    /// </summary>
    [Fact]
    public void StrictnessIsAppliedByTheSeverityOfEachRule()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "Order.cs", Order);
            var config = Config(folder, ".editorconfig", Rule("methods", "suggestion", "method", "pascal_case") + Rule("fields", "warning", "field", "camel_case"));
            var run = new ReviewRun();

            run.AddFindings(Judge(Prepared(folder, new ProjectFileText[] { config }, path), path));
            run.ApplyPolicies(Strictness.For(StrictnessPreset.Strict));

            var result = run.ToResult(TimeSpan.Zero);
            var shown = new List<string>();

            foreach(var finding in result.Findings)
            {
                var rule = result.RuleOf(finding).File;

                shown.Add(finding.Line + " " + finding.Severity + ", " + rule.Main.Effect + " by " + rule.SeveritySource.Key);
            }

            shown.Sort(string.CompareOrdinal);

            Assert.Equal(
                new string[]
                {
                    "3 Block, Blocks by dotnet_naming_rule.fields.severity",
                    "4 Warn, Warns by dotnet_naming_rule.methods.severity",
                    "5 Warn, Warns by dotnet_naming_rule.methods.severity"
                },
                shown);
        }
    }

    /// <summary>
    /// An edit inside a method is not about its name, which was there before.
    /// </summary>
    [Fact]
    public void OnlyAChangeOfTheNameTouchesTheFinding()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "Order.cs", Order);
            var config = Config(folder, ".editorconfig", Rule("methods", "warning", "method", "pascal_case"));
            var findings = Judge(Prepared(folder, new ProjectFileText[] { config }, path), path);

            Assert.Equal(2, findings.Count);
            Assert.Empty(KeptAfter(LineRange.ForLines(7, 10), findings));
            Assert.Equal(5, Assert.Single(KeptAfter(LineRange.ForLines(5, 5), findings)).Line);
        }
    }

    /// <summary>
    /// A name that an interface no file declares may ask for is left out, which is said once for all the files, apart from
    /// what is said of lambdas. The private method beside it is reported.
    /// </summary>
    /// <param name="severity">The severity of the naming rule.</param>
    /// <param name="others">The other lines of the .editorconfig.</param>
    /// <param name="found">The finding of each file.</param>
    /// <param name="notes">The IDs that the notes are about.</param>
    [Theory]
    [InlineData("warning", "", "IDE1006 4", "IDE1006")]
    [InlineData("warning", "lambdas", "IDE1006 4", "IDE0053 IDE1006")]
    [InlineData("none", "lambdas", "", "IDE0053")]
    public void NamesLeftOutAreNotedOnceApartFromLambdas(string severity, string others, string found, string notes)
    {
        using(var folder = new TestFolder())
        {
            var a = Write(folder, "A.cs", Unresolved("A"));
            var b = Write(folder, "B.cs", Unresolved("B"));
            var config = Config(folder, ".editorconfig", Rule("methods", severity, "method", "pascal_case") + (others.Length == 0 ? "" : ArrowLambdas));
            var alone = Prepared(folder, new ProjectFileText[] { config }, a, b);
            var together = Prepared(folder, new ProjectFileText[] { config }, a, b);

            Assert.Equal(found, Places(Judge(alone, a)));
            Assert.Equal(found, Places(Judge(alone, b)));
            Assert.Equal((found + " " + found).Trim(), Places(JudgeFolder(together, folder)));
            Assert.Equal(notes, NotedIds(alone));
            Assert.Equal(alone.Notes, together.Notes);
        }
    }

    /// <summary>
    /// A text from git that reads only as a script is not checked, and the note names the ID once for all the naming rules.
    /// </summary>
    [Fact]
    public void AScriptNamesTheIdOnce()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "Order.cs");
            var config = Config(folder, ".editorconfig", BlankLines + Rule("methods", "warning", "method", "pascal_case") + Rule("locals", "error", "local", "camel_case"));
            var file = new FileToReview("Order.cs", path) { TextFromGit = "var Count = 1;\nSystem.Console.WriteLine(Count)" };

            var findings = Prepared(folder, new ProjectFileText[] { config }, path).AnalyzeFile(file, null, Array.Empty<RuleDefinition>(), out var note);

            Assert.Empty(findings);
            Assert.StartsWith("IDE2000, IDE1006 not checked", note, StringComparison.Ordinal);
        }
    }

    // a method that the interface may ask for, a private one, and a lambda of unknown type
    private static string Unresolved(string name)
    {
        return "public class " + name + " : IMissing\n{\n    public void run() { }\n    private void stop() { Missing.Take(() => { run(); }); }\n}\n";
    }

    /// <summary>
    /// The five lines of a naming rule, its severity first and its style third.
    /// </summary>
    private static string Rule(string name, string severity, string kinds, string capitalization)
    {
        return "dotnet_naming_rule." + name + ".severity = " + severity + "\n"
            + "dotnet_naming_rule." + name + ".symbols = " + name + "\n"
            + "dotnet_naming_rule." + name + ".style = " + name + "\n"
            + "dotnet_naming_symbols." + name + ".applicable_kinds = " + kinds + "\n"
            + "dotnet_naming_style." + name + ".capitalization = " + capitalization + "\n";
    }

    // the lines follow the header of their section, which is line 1
    private static ProjectFileText Config(TestFolder folder, string name, string lines)
    {
        return new ProjectFileText(Path.GetFullPath(name, folder.Path), "[*.cs]\n" + lines);
    }

    private static string Write(TestFolder folder, string name, string text)
    {
        var path = Path.GetFullPath(name, folder.Path);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);

        return path;
    }

    private static IEditorConfigReview Prepared(TestFolder folder, IReadOnlyList<ProjectFileText> configs, params string[] sources)
    {
        var review = CodeAnalyzer.CreateEditorConfigReview(folder.Path);

        foreach(var source in sources)
        {
            review.Prepare(source, configs);
        }

        return review;
    }

    private static IReadOnlyList<Finding> Judge(IEditorConfigReview review, string path)
    {
        return review.AnalyzeFile(new FileToReview(Path.GetFileName(path), path), null, Array.Empty<RuleDefinition>(), out _);
    }

    private static IReadOnlyList<Finding> JudgeFolder(IEditorConfigReview review, TestFolder folder)
    {
        return review.AnalyzeFolder(folder.Path, null, null, Array.Empty<RuleDefinition>()).Findings;
    }

    private static IReadOnlyList<Finding> KeptAfter(LineRange change, IReadOnlyList<Finding> findings)
    {
        return ReachFilter.Keep(findings, new ChangedFile { Path = "Order.cs", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { change } });
    }

    private static string Told(Finding finding)
    {
        return finding.Line + ":" + finding.Column + " " + finding.RuleId + " " + finding.Severity + " " + finding.FileSeverity + " " + finding.Message;
    }

    private static List<string> Told(IReadOnlyList<Finding> findings)
    {
        var told = new List<string>();

        foreach(var finding in findings)
        {
            told.Add(Told(finding));
        }

        return told;
    }

    // the title, the line that names the style and the line that gives the severity
    private static string Origin(FileRule rule)
    {
        return rule.Title + "; " + Origin(rule.Preference) + "; " + Origin(rule.SeveritySource);
    }

    private static string Origin(FileRuleOrigin origin)
    {
        return origin.File + ":" + origin.Line + " " + origin.Key;
    }

    private static string Places(IReadOnlyList<Finding> findings)
    {
        var places = new List<string>();

        foreach(var finding in findings)
        {
            places.Add(finding.RuleId + " " + finding.Line);
        }

        return string.Join(" ", places);
    }

    // the ID each note is about, which stands in parentheses
    private static string NotedIds(IEditorConfigReview review)
    {
        var ids = new List<string>();

        foreach(var note in review.Notes)
        {
            var start = note.AsSpan().IndexOf('(') + 1;

            ids.Add(note.AsSpan(start, "IDE0000".Length).ToString());
        }

        return string.Join(" ", ids);
    }
}