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
/// The review of a file and of a folder reports the variables that are not declared as their .editorconfig files ask. The
/// three preferences share two IDs, and each finding still tells which of them it is about.
/// </summary>
public sealed class VariableReviewTests
{
    private static string BuiltIn { get; } = "csharp_style_var_for_built_in_types";
    private static string Apparent { get; } = "csharp_style_var_when_type_is_apparent";
    private static string Elsewhere { get; } = "csharp_style_var_elsewhere";

    private static string AlwaysVar { get; } = BuiltIn + " = true:warning\n" + Apparent + " = true:warning\n" + Elsewhere + " = true:warning\n";
    private static string VarExceptBuiltIn { get; } = BuiltIn + " = false:warning\n" + Apparent + " = true:warning\n" + Elsewhere + " = true:warning\n";

    private static string LeftOut { get; } =
        "Some variable types were left out of the style checks (IDE0007, IDE0008) because the code read for this review does not show whether changing the declaration would preserve its type.";

    /// <summary>One variable of each kind that is not as asked, from line 12, and two that are.</summary>
    private static string Order { get; } = """
        using System.Collections.Generic;

        public class Thing
        {
            public static Thing Create() { return new Thing(); }
        }

        public class Order
        {
            public void Run(List<Thing> things, Thing[] all)
            {
                Thing made = Thing.Create();
                var count = things.Count;


                ref Thing first = ref all[0];
                int kept = things.Count;
                var known = new Thing();

                foreach(Thing thing in things)
                {
                }
            }
        }

        """;

    /// <summary>Declarations whose code goes over several lines, all with their type written.</summary>
    private static string Report { get; } = """
        using System.Collections.Generic;
        using System.IO;

        public class Report
        {
            public void Write(List<string> lines, Dictionary<string, int> counts)
            {
                foreach(string line in lines)
                {
                    counts.Remove(line);
                }

                foreach((string name, int count) in counts)
                {
                    lines.Add(name);
                }

                using(StringReader reader = new StringReader(""))
                {
                    reader.Read();
                }

                for(int i = 0;
                    i < lines.Count;
                    i++)
                {
                    lines.Clear();
                }

                string joined = string.Concat(
                    "a",
                    "b");

                if(int.TryParse(joined, out int parsed))
                {
                    lines.Add(joined);
                }
            }
        }

        """;

    private static string Sibling { get; } = """
        public class Thing { }

        public static class Factory
        {
            public static Thing Create() { return new Thing(); }
            public static int Count() { return 1; }
        }

        """;

    /// <summary>
    /// The kinds of variables ask for different forms at different severities, set in two files: the findings are in the
    /// order of the file among those of another check, each at the type alone and with the lines of its own preference. A
    /// folder gives the same as the file alone.
    /// </summary>
    [Fact]
    public void EachVariableIsReportedByThePreferenceOfItsKind()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "child/Order.cs", Order);
            var outer = Config(folder, ".editorconfig", "dotnet_style_allow_multiple_blank_lines_experimental = false:warning\n"
                + BuiltIn + " = false\n" + Apparent + " = true:warning\ndotnet_diagnostic.IDE0008.severity = error\n");
            var inner = Config(folder, "child/.editorconfig", Elsewhere + " = true:suggestion\n");
            var review = Prepared(folder, new ProjectFileText[] { outer, inner }, path);

            var findings = Judge(review, path);

            var expected = new string[]
            {
                "12:9 IDE0007 Warn warning Use var instead of an explicit type.",
                "13:9 IDE0008 Block error Use an explicit type instead of var.",
                "14:1 IDE2000 Warn warning Avoid multiple blank lines.",
                "16:13 IDE0007 Warn suggestion Use var instead of an explicit type.",
                "20:17 IDE0007 Warn suggestion Use var instead of an explicit type."
            };

            Assert.Equal(expected, Told(findings));
            Assert.Equal(expected, Told(JudgeFolder(review, folder)));
            Assert.Equal(
                "Use var instead of an explicit type; .editorconfig:4 " + Apparent + "; .editorconfig:4 " + Apparent,
                Origin(findings[0].ResolvedFileRule));
            Assert.Equal(
                "Use an explicit type instead of var; .editorconfig:3 " + BuiltIn + "; .editorconfig:5 dotnet_diagnostic.IDE0008.severity",
                Origin(findings[1].ResolvedFileRule));
            Assert.Equal(
                "Use var instead of an explicit type; child/.editorconfig:2 " + Elsewhere + "; child/.editorconfig:2 " + Elsewhere,
                Origin(findings[3].ResolvedFileRule));
            Assert.Same(findings[3].ResolvedFileRule, findings[4].ResolvedFileRule);
            Assert.Equal(path, findings[0].File);
            Assert.Equal(FindingSource.EditorConfig, findings[0].Source);
            Assert.Empty(review.Notes);
        }
    }

    /// <summary>
    /// A change is about a variable when it touches its declaration, on whichever of its lines. One in the body of a loop or
    /// of a "using", or in the rest of the header of a "for", is not.
    /// </summary>
    /// <param name="line">The line that changed.</param>
    /// <param name="kept">The lines of the findings that are about the change.</param>
    [Theory]
    [InlineData(8, "8")]
    [InlineData(10, "")]
    [InlineData(13, "13 13")]
    [InlineData(15, "")]
    [InlineData(18, "18")]
    [InlineData(20, "")]
    [InlineData(23, "23")]
    [InlineData(24, "")]
    [InlineData(27, "")]
    [InlineData(32, "30")]
    [InlineData(34, "34")]
    [InlineData(36, "")]
    public void OnlyAChangeOfTheDeclarationTouchesTheFinding(int line, string kept)
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "Report.cs", Report);
            var review = Prepared(folder, new ProjectFileText[] { Config(folder, ".editorconfig", AlwaysVar) }, path);
            var change = new ChangedFile { Path = "Report.cs", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { LineRange.ForLines(line, line) } };

            var alone = Judge(review, path);
            var together = JudgeFolder(review, folder);

            Assert.Equal("8 13 13 18 23 30 34", Lines(alone));
            Assert.Equal(kept, Lines(ReachFilter.Keep(alone, change)));
            Assert.Equal(kept, Lines(ReachFilter.Keep(together, change)));
        }
    }

    /// <summary>
    /// A file reviewed by name is read without the others, so a variable that rests on one of them is left out, which is
    /// said once for all the files. So does a folder that lacks the file; one that has it gives the finding and no note.
    /// </summary>
    /// <param name="statement">The declaration, on line 5.</param>
    /// <param name="id">The ID it breaks once the other file is read.</param>
    [Theory]
    [InlineData("Thing made = Factory.Create();", "IDE0007")]
    [InlineData("var count = Factory.Count();", "IDE0008")]
    public void AVariableThatRestsOnAnUnreadFileIsNotedOnceAndNotReported(string statement, string id)
    {
        using(var folder = new TestFolder())
        {
            var configs = new ProjectFileText[] { Config(folder, ".editorconfig", VarExceptBuiltIn) };
            var a = Write(folder, "A.cs", Method("A", statement));
            var b = Write(folder, "B.cs", Method("B", statement));
            var missing = Prepared(folder, configs, a, b);

            Assert.Empty(JudgeFolder(missing, folder));
            Assert.Equal(new string[] { LeftOut }, missing.Notes);

            Write(folder, "Sibling.cs", Sibling);

            var alone = Prepared(folder, configs, a, b);
            var together = Prepared(folder, configs, a, b);

            Assert.Empty(Judge(alone, a));
            Assert.Empty(Judge(alone, b));
            Assert.Equal(new string[] { LeftOut }, alone.Notes);

            var findings = JudgeFolder(together, folder);

            Assert.Equal("5 5", Lines(findings));
            Assert.Equal(id, findings[0].RuleId);
            Assert.Equal(id, findings[1].RuleId);
            Assert.Empty(together.Notes);
        }
    }

    /// <summary>
    /// With no preference that asks for a change, a file has no finding and no note, whatever cannot be told of it.
    /// </summary>
    /// <param name="lines">The lines of the .editorconfig, parted by "|".</param>
    [Theory]
    [InlineData("dotnet_diagnostic.IDE0007.severity = error|dotnet_diagnostic.IDE0008.severity = error")]
    [InlineData("csharp_style_var_for_built_in_types = true:none|csharp_style_var_when_type_is_apparent = true:silent|csharp_style_var_elsewhere = true:none")]
    [InlineData("csharp_style_var_elsewhere = true:warning|dotnet_diagnostic.IDE0007.severity = none")]
    [InlineData("csharp_style_var_for_built_in_types = false:warning|csharp_style_var_when_type_is_apparent = false:warning|csharp_style_var_elsewhere = false:warning")]
    public void AnUnresolvedVariableNobodyAsksAboutIsQuiet(string lines)
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "A.cs", Method("A", "Thing made = Factory.Create(); string text = \"\";"));
            var review = Prepared(folder, new ProjectFileText[] { Config(folder, ".editorconfig", lines.Replace('|', '\n') + "\n") }, path);

            Assert.Empty(Judge(review, path));
            Assert.Empty(JudgeFolder(review, folder));
            Assert.Empty(review.Notes);
        }
    }

    /// <summary>
    /// A text from git that reads only as a script is not checked, also with preferences for variables alone, and the note
    /// names each ID once.
    /// </summary>
    /// <param name="preferBuiltInVar">What the preference for built-in types asks for.</param>
    /// <param name="ids">How the note starts.</param>
    [Theory]
    [InlineData("true", "IDE0007 not checked")]
    [InlineData("false", "IDE0008, IDE0007 not checked")]
    public void AScriptNamesEachIdOnce(string preferBuiltInVar, string ids)
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "Order.cs");
            var lines = BuiltIn + " = " + preferBuiltInVar + ":warning\n" + Apparent + " = true:warning\n" + Elsewhere + " = true:warning\n";
            var file = new FileToReview("Order.cs", path) { TextFromGit = "int count = 1;\nSystem.Console.WriteLine(count)" };
            var review = Prepared(folder, new ProjectFileText[] { Config(folder, ".editorconfig", lines) }, path);

            var findings = review.AnalyzeFile(file, null, Array.Empty<RuleDefinition>(), out var note);

            Assert.Empty(findings);
            Assert.StartsWith(ids, note, StringComparison.Ordinal);
            Assert.Empty(review.Notes);
        }
    }

    private static string Method(string name, string statement)
    {
        return "public class " + name + "\n{\n    public void Run()\n    {\n        " + statement + "\n    }\n}\n";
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

    private static List<string> Told(IReadOnlyList<Finding> findings)
    {
        var told = new List<string>();

        foreach(var finding in findings)
        {
            told.Add(finding.Line + ":" + finding.Column + " " + finding.RuleId + " " + finding.Severity + " " + finding.FileSeverity + " " + finding.Message);
        }

        return told;
    }

    private static string Lines(IReadOnlyList<Finding> findings)
    {
        var lines = new List<string>();

        foreach(var finding in findings)
        {
            lines.Add(finding.Line.ToString());
        }

        return string.Join(" ", lines);
    }

    // the title, the line that gives the preference and the line that gives the severity
    private static string Origin(FileRule rule)
    {
        return rule.Title + "; " + Origin(rule.Preference) + "; " + Origin(rule.SeveritySource);
    }

    private static string Origin(FileRuleOrigin origin)
    {
        return origin.File + ":" + origin.Line + " " + origin.Key;
    }
}