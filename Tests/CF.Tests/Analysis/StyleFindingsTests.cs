using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Analysis.Style;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Languages.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// A style finding brings the lines that decided it, so a review names them without listing the repository's rules.
/// </summary>
public sealed class StyleFindingsTests
{
    private static string Root { get; } = "/repo";
    private static string Option { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string ListedId { get; } = "CA1822";
    private static string Code { get; } = "class A\n{\n    void M()\n    {\n        M();\n\n\n        M();\n    }\n}\n";

    /// <summary>A file that breaks all four checks, its modifiers on two lines.</summary>
    private static string Order { get; } = "namespace Shop\n{\n    using System;\n\n    static\n    public class Order\n    {\n        int _a;\n\n\n        int _b;\n    }\n}\n";

    private static string FourChecks { get; } = "[*.cs]\n" + Option + " = false\ncsharp_style_namespace_declarations = file_scoped:warning\n"
        + "csharp_using_directive_placement = outside_namespace:warning\ncsharp_preferred_modifier_order = public,static:suggestion\ndotnet_diagnostic.IDE2000.severity = warning\n";

    /// <summary>One body of every kind, all behind arrows, and two blank lines on lines 12 and 13.</summary>
    private static string Money { get; } = """
        namespace Shop;

        public class Money
        {
            private int _n;
            public Money() => _n = 1;
            public int Cents => _n;
            public int this[int i] => i;
            public int Rest { get => _n; }
            public static Money operator +(Money a, Money b) => a;
            public static implicit operator int(Money money) => money._n;


            public int Sum()
                => _n;
            public void Run()
            {
                int Twice() => 2;
                System.Func<int> one = () => 1;
            }
        }
        """;

    /// <summary>
    /// Asks for braces everywhere. The operators share a preference and not a severity, and the severity of methods has a
    /// line of its own.
    /// </summary>
    private static string Braces { get; } = "[*.cs]\n" + Option + " = false:warning\n" + Bodies("constructors", "false:error") + Bodies("properties", "false:warning")
        + Bodies("indexers", "false:warning") + Bodies("accessors", "false:suggestion") + Bodies("operators", "false:error") + Bodies("methods", "false")
        + Bodies("local_functions", "false:error") + Bodies("lambdas", "false:suggestion")
        + "dotnet_diagnostic.IDE0022.severity = error\ndotnet_diagnostic.IDE0023.severity = suggestion\n";

    /// <summary>A class whose one lambda is given to something no file here declares, so its type is not known.</summary>
    private static string Unresolved { get; } = "class A\n{\n    void M()\n    {\n        Missing.Take(() => { M(); });\n\n\n        M();\n    }\n}\n";

    /// <summary>A .editorconfig chain whose preference and severity come from two lines; see <see cref="Expand" />.</summary>
    private static string BaseConfig { get; } = "[*.cs] P # [*.cs] S #";

    private int _listings;

    /// <summary>The line that sets the preference for one kind of body.</summary>
    private static string Bodies(string kind, string value)
    {
        return "csharp_style_expression_bodied_" + kind + " = " + value + "\n";
    }

    private static SemanticModel ModelOf(string code)
    {
        var tree = CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken);
        var references = new List<MetadataReference>();

        foreach(var path in ReferenceAssemblies.Installed())
        {
            references.Add(LoadedReferences.Of(path));
        }

        return CSharpCompilation.Create("Sample", new SyntaxTree[] { tree }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).GetSemanticModel(tree);
    }

    private static StyleFileReview ReviewOf(string source, StyleOptions options, ProjectContext project)
    {
        return new StyleFileReview { Path = source, Project = project, Options = options, Reporter = new StyleFindings(Root) };
    }

    private static IReadOnlyList<Finding> Check(string code, StyleFileReview review)
    {
        return review.Reporter.ForFile(ModelOf(code), review);
    }

    /// <summary>The findings of a file at the root, under one .editorconfig.</summary>
    private static IReadOnlyList<Finding> Check(string code, string config)
    {
        var source = Root + "/A.cs";

        return Check(code, ReviewOf(source, OptionsUnder(source, config, string.Empty), ProjectOf(12)));
    }

    private static ProjectContext ProjectOf(int version)
    {
        return new ProjectContext(Root, null, null, null) { LanguageVersion = new Version(version, 0) };
    }

    private static StyleOptions OptionsUnder(string source, string root, string child)
    {
        var configs = new ProjectFileText[]
        {
            new ProjectFileText(Root + "/.editorconfig", root),
            new ProjectFileText(Root + "/child/.editorconfig", child)
        };

        return new EditorConfigStyle(configs).ForFile(source);
    }

    /// <summary>The findings of <see cref="Order" /> in the folder below, in a project of the C# version given.</summary>
    private static IReadOnlyList<Finding> OrderFindings(int version)
    {
        var source = Root + "/child/Order.cs";
        var options = OptionsUnder(source, FourChecks, "[Order.cs]\ndotnet_diagnostic.IDE0065.severity = error\n");

        return Check(Order, ReviewOf(source, options, ProjectOf(version)));
    }

    /// <summary>
    /// The root file sets the severity given; the folder below sets error for B.cs alone. The finding is reported under
    /// the path in the repository, as a review reports it.
    /// </summary>
    private static Finding FindingIn(string path, string severity)
    {
        var root = "[*.cs]\n" + Option + " = false:silent\ndotnet_diagnostic.IDE2000.severity = " + severity + "\n";

        return FindingUnder(path, root, "[B.cs]\ndotnet_diagnostic.IDE2000.severity = error\n");
    }

    /// <summary>The one finding of a file under a root .editorconfig and one in the folder below it.</summary>
    private static Finding FindingUnder(string path, string root, string child)
    {
        var source = Root + "/" + path;

        var finding = Assert.Single(Check(Code, ReviewOf(source, OptionsUnder(source, root, child), null)));

        return finding.InFile(path);
    }

    private static Finding[] ListedFindings()
    {
        return new Finding[]
        {
            new Finding { RuleId = ListedId, Source = FindingSource.EditorConfig, File = "A.cs", Line = 1, FileSeverity = "warning" },
            new Finding { RuleId = ListedId, Source = FindingSource.EditorConfig, File = "C.cs", Line = 1, FileSeverity = "warning" }
        };
    }

    private IReadOnlyList<FileRule> ListRules()
    {
        _listings++;

        var request = new CSharpFileRuleRequest
        {
            Id = ListedId,
            Title = "Mark members as static",
            Setting = "warning",
            State = FileRuleState.On,
            Severity = Severity.Warn,
            File = ".editorconfig",
            Line = 4
        };

        return new FileRule[] { FileRule.ForCSharp(request) };
    }

    private static string Describe(FileRuleOrigin origin)
    {
        return origin.File + ":" + origin.Line + " [" + origin.Section + "] " + origin.Key + "=" + origin.Value;
    }

    private static string Shown(FileRule rule, string path)
    {
        var place = rule.ForPath(path);
        var shown = place.Effect + " for " + rule.Scope(place) + ", " + rule.File + " line " + place.Line;

        foreach(var line in place.Lines)
        {
            shown += "; " + line.Number + " " + line.Text;
        }

        return shown;
    }

    private static string Placed(Finding finding)
    {
        var reach = finding.Reach.Own;

        return finding.RuleId + " " + finding.Line + ":" + finding.Column + " in " + reach.StartLine + ":" + reach.StartColumn + "-" + reach.EndLine + ":" + reach.EndColumn
            + " " + finding.Severity + " " + finding.FileSeverity;
    }

    private static string[] IdsOf(IReadOnlyList<Finding> findings)
    {
        var ids = new string[findings.Count];

        for(var i = 0; i < ids.Length; i++)
        {
            ids[i] = findings[i].RuleId;
        }

        return ids;
    }

    /// <summary>
    /// Four checks on one file: each finding has its own ID, place, reach and lines, and they come in the order of the file.
    /// </summary>
    [Fact]
    public void EachCheckOfAFileReportsUnderItsOwnRule()
    {
        var findings = OrderFindings(10);

        Assert.Equal(4, findings.Count);
        Assert.Equal("IDE0161 1:11 in 1:1-1:15 Warn warning", Placed(findings[0]));
        Assert.Equal("IDE0065 3:5 in 3:5-3:18 Block error", Placed(findings[1]));
        Assert.Equal("IDE0036 5:5 in 5:5-6:11 Warn suggestion", Placed(findings[2]));
        Assert.Equal("IDE2000 9:1 in 9:1-10:1 Warn warning", Placed(findings[3]));

        foreach(var finding in findings)
        {
            Assert.Equal(finding.RuleId, finding.ResolvedFileRule.Id);
            Assert.Equal(Root + "/child/Order.cs", finding.File);
            Assert.NotNull(finding.ResolvedFileRule.ForPath("child/Order.cs"));
            Assert.Null(finding.ResolvedFileRule.ForPath("child/Other.cs"));
        }

        Assert.Equal(".editorconfig:3 [*.cs] csharp_style_namespace_declarations=file_scoped:warning", Describe(findings[0].ResolvedFileRule.SeveritySource));
        Assert.Equal(".editorconfig:4 [*.cs] csharp_using_directive_placement=outside_namespace:warning", Describe(findings[1].ResolvedFileRule.Preference));
        Assert.Equal("child/.editorconfig:2 [Order.cs] dotnet_diagnostic.IDE0065.severity=error", Describe(findings[1].ResolvedFileRule.SeveritySource));
        Assert.Equal(".editorconfig:5 [*.cs] csharp_preferred_modifier_order=public,static:suggestion", Describe(findings[2].ResolvedFileRule.Preference));
        Assert.Equal(".editorconfig:6 [*.cs] dotnet_diagnostic.IDE2000.severity=warning", Describe(findings[3].ResolvedFileRule.SeveritySource));
    }

    /// <summary>
    /// The file's own project decides whether a file-scoped namespace is asked for; the other checks do not depend on it.
    /// </summary>
    [Fact]
    public void AnOlderLanguageLeavesOnlyTheNamespaceOut()
    {
        Assert.Equal(new string[] { "IDE0065", "IDE0036", "IDE2000" }, IdsOf(OrderFindings(9)));
    }

    /// <summary>
    /// The title and the message tell which way the preference goes.
    /// </summary>
    /// <param name="namespaces">The form of the namespace asked for.</param>
    /// <param name="usings">The place of the directives asked for.</param>
    /// <param name="code">A file that has both the other way.</param>
    /// <param name="expected">What is told, in the order of the file.</param>
    [Theory]
    [InlineData("block_scoped", "inside_namespace", "using System;\nnamespace Shop;\n",
        "Place using directives inside the namespace: Place this using directive inside the namespace. | Convert to block-scoped namespace: Declare this namespace with braces around its code.")]
    [InlineData("file_scoped", "outside_namespace", "namespace Shop\n{\n    using System;\n}\n",
        "Convert to file-scoped namespace: Declare this namespace for the whole file, without braces. | Place using directives outside the namespace: Place this using directive outside the namespace.")]
    public void TheWordsFollowThePreference(string namespaces, string usings, string code, string expected)
    {
        var config = "[*.cs]\ncsharp_style_namespace_declarations = " + namespaces + ":warning\ncsharp_using_directive_placement = " + usings + ":warning\n";

        Assert.Equal(expected, Told(Check(code, config)));
    }

    private static string Told(IReadOnlyList<Finding> findings)
    {
        var told = new List<string>();

        foreach(var finding in findings)
        {
            told.Add(finding.ResolvedFileRule.Title + ": " + finding.Message);
        }

        return string.Join(" | ", told);
    }

    /// <summary>
    /// Every check of bodies on one file with a check of the text: each finding has the ID, place, reach, severity and
    /// title of its own check, and they come in the order of the file. The method's severity stands on its own line, so
    /// its whole declaration is marked, while a change still has to touch the body.
    /// </summary>
    [Fact]
    public void EachBodyReportsUnderItsOwnRuleInTheOrderOfTheFile()
    {
        var findings = Check(Money, Braces);
        var places = new List<string>();

        foreach(var finding in findings)
        {
            places.Add(Placed(finding) + " " + finding.ResolvedFileRule.Title);
        }

        var expected = new string[]
        {
            "IDE0021 6:20 in 6:20-6:30 Block error Use block body for constructor",
            "IDE0025 7:22 in 7:22-7:28 Warn warning Use block body for property",
            "IDE0026 8:28 in 8:28-8:33 Warn warning Use block body for indexer",
            "IDE0027 9:27 in 9:27-9:33 Warn suggestion Use block body for accessor",
            "IDE0024 10:54 in 10:54-10:59 Block error Use block body for operator",
            "IDE0023 11:54 in 11:54-11:66 Warn suggestion Use block body for conversion operator",
            "IDE2000 12:1 in 12:1-13:1 Warn warning Avoid multiple blank lines",
            "IDE0022 14:5 in 15:9-15:15 Block error Use block body for method",
            "IDE0061 18:21 in 18:21-18:26 Block error Use block body for local function",
            "IDE0053 19:32 in 19:35-19:39 Warn suggestion Use block body for lambda"
        };

        Assert.Equal(expected, places);
        Assert.Equal(Describe(findings[4].ResolvedFileRule.Preference), Describe(findings[5].ResolvedFileRule.Preference));
        Assert.EndsWith("dotnet_diagnostic.IDE0023.severity=suggestion", Describe(findings[5].ResolvedFileRule.SeveritySource), StringComparison.Ordinal);
        Assert.EndsWith("csharp_style_expression_bodied_operators=false:error", Describe(findings[4].ResolvedFileRule.SeveritySource), StringComparison.Ordinal);
    }

    /// <summary>
    /// With only the check of local functions on, one inside a method is still found, and the arrows of the property and
    /// the lambda beside it are left alone.
    /// </summary>
    [Fact]
    public void ALocalFunctionIsFoundWhenOnlyItsOwnCheckIsOn()
    {
        var code = "class A\n{\n    int P => 1;\n    int M()\n    {\n        int Twice() => 2;\n        System.Func<int> one = () => 1;\n"
            + "        return Twice() + one();\n    }\n}\n";

        var finding = Assert.Single(Check(code, "[*.cs]\n" + Bodies("local_functions", "false:warning")));

        Assert.Equal("IDE0061 6:21 in 6:21-6:26 Warn warning", Placed(finding));
    }

    /// <summary>
    /// The words tell which form is asked for, and the one that depends on the line says so.
    /// </summary>
    /// <param name="value">The preference for methods.</param>
    /// <param name="body">A body of the other form.</param>
    /// <param name="expected">What is told.</param>
    [Theory]
    [InlineData("false", "=> 1;", "Use block body for method: Write the body of this method with braces.")]
    [InlineData("true", "{ return 1; }", "Use expression body for method: Write the body of this method as an expression after an arrow, without braces.")]
    [InlineData("when_on_single_line", "{ return 1; }",
        "Use expression body for method when it fits on one line: Write the body of this method as an expression after an arrow, without braces.")]
    public void TheWordsOfABodyFollowThePreference(string value, string body, string expected)
    {
        Assert.Equal(expected, Told(Check("class A { int M() " + body + " }", "[*.cs]\n" + Bodies("methods", value + ":warning"))));
    }

    /// <summary>
    /// The findings of one check in a file share its rule. A change counts for a body it touches, for the arrow around a
    /// lambda too, and never for a member beside it, a signature, or a block that only holds an arrow.
    /// </summary>
    [Fact]
    public void AChangeInABodyReachesThatBodyAndTheArrowsAroundIt()
    {
        var code = "class A\n{\n    int First()\n        => 1;\n    int Second()\n        => Keep(\n            () => 2);\n    int Keep(System.Func<int> work)\n    {\n"
            + "        int Inner() => work();\n        return Inner();\n    }\n}\n";
        var findings = new List<Finding>(Check(code, Braces)).ToArray();

        Assert.Equal(new string[] { "IDE0022", "IDE0022", "IDE0053", "IDE0061" }, IdsOf(findings));
        Assert.Same(findings[0].ResolvedFileRule, findings[1].ResolvedFileRule);

        Assert.Empty(KeptAfter(LineRange.ForLines(3, 3), findings));
        Assert.Same(findings[0], Assert.Single(KeptAfter(LineRange.ForLines(4, 4), findings)));
        Assert.Same(findings[1], Assert.Single(KeptAfter(LineRange.ForLines(6, 6), findings)));
        Assert.Equal(new string[] { "IDE0022", "IDE0053" }, IdsOf(KeptAfter(LineRange.ForLines(7, 7), findings)));
        Assert.Equal(new string[] { "IDE0061" }, IdsOf(KeptAfter(LineRange.ForLines(10, 10), findings)));
        Assert.Empty(KeptAfter(LineRange.ForLines(11, 11), findings));
    }

    /// <summary>
    /// A lambda is told when its type is proven to stay. Only one whose type the file does not tell is missing evidence:
    /// not one known to change, not one that is not checked, and not a method whose C# version is unknown.
    /// </summary>
    /// <param name="setting">The preference, and a severity after a bar.</param>
    /// <param name="call">What the lambda is given to.</param>
    /// <param name="ids">What is told of the file.</param>
    /// <param name="isMissing">Whether evidence was missing.</param>
    [Theory]
    [InlineData("lambdas = true:warning", "One", "IDE0053", false)]
    [InlineData("lambdas = true:warning", "Two", "", false)]
    [InlineData("lambdas = true:warning", "Missing.Take", "", true)]
    [InlineData("lambdas = true:warning|dotnet_diagnostic.IDE0053.severity = none", "Missing.Take", "", false)]
    [InlineData("methods = true:warning", "Missing.Take", "", false)]
    public void OnlyALambdaOfUnknownTypeIsMissingEvidence(string setting, string call, string ids, bool isMissing)
    {
        var code = "class A\n{\n    int _n;\n    void One(System.Action work) { }\n    void Two(System.Action work) { }\n    void Two(System.Func<int> work) { }\n"
            + "    void M() { " + call + "(() => { _n = 1; }); }\n}\n";
        var source = Root + "/A.cs";
        var review = ReviewOf(source, OptionsUnder(source, "[*.cs]\ncsharp_style_expression_bodied_" + setting.Replace('|', '\n') + "\n", string.Empty), null);

        Assert.Equal(ids, string.Join(' ', IdsOf(Check(code, review))));
        Assert.Equal(isMissing, review.MissingBinding);
    }

    /// <summary>
    /// The bodies checked are those of the text under review: the file on disk, the text captured from it, or the text git
    /// holds. The finding names the source file whichever it is.
    /// </summary>
    [Fact]
    public void TheBodiesOfTheTextUnderReviewAreChecked()
    {
        using(var folder = new TestFolder())
        {
            var path = Write(folder, "A.cs", "class A\n{\n    int M() => 1;\n}\n");
            var review = Prepared(folder, Braces, path);
            var onDisk = new FileToReview("A.cs", path);
            var captured = new FileToReview("A.cs", path) { TextFromWorkingFolder = "class A\n{\n\n    int M() => 1;\n}\n" };
            var fromGit = new FileToReview("A.cs", path) { TextFromGit = "class A\n{\n    int _n;\n\n    int M() => 1;\n}\n" };

            Assert.Equal("IDE0022 3 " + path, PlaceOf(review, onDisk));
            Assert.Equal("IDE0022 4 " + path, PlaceOf(review, captured));
            Assert.Equal("IDE0022 5 " + path, PlaceOf(review, fromGit));
            Assert.Empty(review.Notes);
        }
    }

    /// <summary>
    /// A text from git that reads only as a script is not checked, and the note names every check that was on for it.
    /// </summary>
    [Fact]
    public void AScriptNamesEveryCheckLeftOut()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "A.cs");
            var file = new FileToReview("A.cs", path) { TextFromGit = "System.Action a = () => Missing.Take();\nMissing.Take(() => 1)" };
            var review = Prepared(folder, Braces, path);

            Assert.Empty(review.AnalyzeFile(file, null, Array.Empty<RuleDefinition>(), out var note));
            Assert.StartsWith("IDE2000, IDE0021, IDE0022, IDE0023, IDE0024, IDE0025, IDE0026, IDE0027, IDE0053, IDE0061 not checked", note, StringComparison.Ordinal);
            Assert.Empty(review.Notes);
        }
    }

    /// <summary>
    /// Missing evidence in two files is told in one sentence that names neither, whether they are read one at a time or as
    /// a folder, and their other findings stay.
    /// </summary>
    [Fact]
    public void MissingEvidenceIsNotedOnceForAllFiles()
    {
        using(var folder = new TestFolder())
        {
            var config = "[*.cs]\n" + Option + " = false:warning\n" + Bodies("lambdas", "true:warning");
            var a = Write(folder, "A.cs", Unresolved);
            var b = Write(folder, "B.cs", Unresolved.Replace("class A", "class B", StringComparison.Ordinal));
            var alone = Prepared(folder, config, a, b);
            var together = Prepared(folder, config, a, b);

            Assert.Equal("IDE2000 6 " + a, PlaceOf(alone, new FileToReview("A.cs", a)));
            Assert.Equal("IDE2000 6 " + b, PlaceOf(alone, new FileToReview("B.cs", b)));
            Assert.Equal(new string[] { "IDE2000", "IDE2000" }, IdsOf(together.AnalyzeFolder(folder.Path, null, null, Array.Empty<RuleDefinition>()).Findings));

            var note = Assert.Single(alone.Notes);

            Assert.Equal(note, Assert.Single(together.Notes));
            Assert.Contains("IDE0053", note, StringComparison.Ordinal);
            Assert.DoesNotContain(".cs", note, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Two projects read in one compilation: a body is asked to become an arrow only in the one whose C# has it, and to
    /// lose its arrow in both.
    /// </summary>
    [Fact]
    public void EachFileOfAFolderIsCheckedForTheVersionOfItsOwnProject()
    {
        using(var folder = new TestFolder())
        {
            var code = "\n{\n    int _n;\n    int P => _n;\n    int M() { return _n; }\n}\n";

            Write(folder, "new/New.csproj", ProjectFile("12.0"));
            Write(folder, "old/Old.csproj", ProjectFile("5"));

            var late = Write(folder, "new/New.cs", "class New" + code);
            var early = Write(folder, "old/Old.cs", "class Old" + code);
            var review = Prepared(folder, "[*.cs]\n" + Bodies("methods", "true:warning") + Bodies("properties", "false:warning"), late, early);

            var findings = review.AnalyzeFolder(folder.Path, null, null, Array.Empty<RuleDefinition>()).Findings;

            Assert.Equal(new string[] { "IDE0025", "IDE0022", "IDE0025" }, IdsOf(findings));
            Assert.Equal(new string[] { late, late, early }, new string[] { findings[0].File, findings[1].File, findings[2].File });
        }
    }

    private static string ProjectFile(string version)
    {
        return "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><LangVersion>" + version + "</LangVersion></PropertyGroup></Project>";
    }

    private static string Write(TestFolder folder, string name, string text)
    {
        var path = Path.GetFullPath(name, folder.Path);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);

        return path;
    }

    /// <summary>A review with one .editorconfig for each of the source files.</summary>
    private static CSharpEditorConfigReview Prepared(TestFolder folder, string config, params string[] sources)
    {
        var configs = new ProjectFileText[] { new ProjectFileText(Path.Combine(folder.Path, ".editorconfig"), config) };
        var review = new CSharpEditorConfigReview(folder.Path);

        foreach(var source in sources)
        {
            review.Prepare(source, configs);
        }

        return review;
    }

    /// <summary>The place of the one finding of a file, which has no note of its own.</summary>
    private static string PlaceOf(CSharpEditorConfigReview review, FileToReview file)
    {
        var finding = Assert.Single(review.AnalyzeFile(file, null, Array.Empty<RuleDefinition>(), out var note));

        Assert.Null(note);

        return finding.RuleId + " " + finding.Line + " " + finding.File;
    }

    /// <summary>
    /// One ID, two files, two settings: each finding names its own lines, the first block and warning included.
    /// </summary>
    [Fact]
    public void EachFileKeepsTheLinesThatDecidedItsOwnFinding()
    {
        var run = new ReviewRun();

        run.AddFindings(new Finding[] { FindingIn("A.cs", "warning") });
        run.AddFindings(new Finding[] { FindingIn("child/B.cs", "warning") });
        run.ApplyPolicies(Strictness.Standard, readFileRules: ListRules);
        var result = run.ToResult(TimeSpan.Zero);

        Assert.Equal(0, _listings);
        Assert.Empty(Check(Code, ReviewOf(Root + "/A.cs", StyleOptions.AllOff, null)));

        var outer = result.Findings[0];
        var inner = result.Findings[1];
        var outerRule = result.RuleOf(outer).File;
        var innerRule = result.RuleOf(inner).File;

        Assert.Equal("A.cs IDE2000 6:1 Warn warning csharp", outer.File + " " + outer.RuleId + " " + outer.Line + ":" + outer.Column + " " + outer.Severity + " " + outer.FileSeverity + " " + outer.Language);
        Assert.Equal(Severity.Block, inner.Severity);
        Assert.Equal(".editorconfig:2 [*.cs] " + Option + "=false:silent", Describe(outerRule.Preference));
        Assert.Equal(".editorconfig:3 [*.cs] dotnet_diagnostic.IDE2000.severity=warning", Describe(outerRule.SeveritySource));
        Assert.Equal(".editorconfig:2 [*.cs] " + Option + "=false:silent", Describe(innerRule.Preference));
        Assert.Equal("child/.editorconfig:2 [B.cs] dotnet_diagnostic.IDE2000.severity=error", Describe(innerRule.SeveritySource));
        Assert.Equal("Warns for *.cs, .editorconfig line 3; 2 " + Option + " = false:silent; 3 dotnet_diagnostic.IDE2000.severity = warning", Shown(outerRule, "A.cs"));
        Assert.Equal("Blocks for B.cs, child/.editorconfig line 2; 2 dotnet_diagnostic.IDE2000.severity = error", Shown(innerRule, "child/B.cs"));
        Assert.Null(innerRule.ForPath("A.cs"));
    }

    /// <summary>
    /// The finding and the rule shown beside it get the same effect from the file's word.
    /// </summary>
    /// <param name="preset">The strictness of the review.</param>
    /// <param name="word">The severity the file sets.</param>
    /// <param name="expected">The effect on the finding.</param>
    /// <param name="shown">The effect the rule shows.</param>
    [Theory]
    [InlineData(StrictnessPreset.Strict, "warning", Severity.Block, "Blocks")]
    [InlineData(StrictnessPreset.Strict, "suggestion", Severity.Warn, "Warns")]
    public void StrictnessIsAppliedOnceToTheFindingAndItsRule(StrictnessPreset preset, string word, Severity expected, string shown)
    {
        var run = new ReviewRun();

        run.AddFindings(new Finding[] { FindingIn("A.cs", word) });
        run.ApplyPolicies(Strictness.For(preset));
        var result = run.ToResult(TimeSpan.Zero);

        var finding = Assert.Single(result.Findings);
        var rule = result.RuleOf(finding).File;

        Assert.Equal(expected, finding.Severity);
        Assert.Equal(expected, rule.Severity);
        Assert.Equal(shown, rule.Main.Effect);
        Assert.Equal(word, rule.Setting);
    }

    /// <summary>
    /// A finding with its own rule and findings without one, in either order: one listing, and each gets its own.
    /// </summary>
    /// <param name="listedFirst">Whether the findings that need the listing come first.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MixedFindingsListTheRepositoryRulesOnce(bool listedFirst)
    {
        var run = new ReviewRun();
        var resolved = new Finding[] { FindingIn("A.cs", "warning") };

        if(listedFirst)
        {
            run.AddFindings(ListedFindings());
            run.AddFindings(resolved);
        }
        else
        {
            run.AddFindings(resolved);
            run.AddFindings(ListedFindings());
        }

        run.ApplyPolicies(Strictness.Standard, readFileRules: ListRules);
        var result = run.ToResult(TimeSpan.Zero);

        Assert.Equal(1, _listings);
        Assert.Equal(3, result.Findings.Count);

        foreach(var finding in result.Findings)
        {
            var rule = result.RuleOf(finding).File;

            Assert.Equal(finding.RuleId, rule.Id);
            Assert.Equal(string.CompareOrdinal(finding.RuleId, ListedId) != 0, rule.SeveritySource != null);
        }
    }

    /// <summary>
    /// Two trees report the same finding, and one line behind the preference or the severity differs: both stay, each
    /// with its own lines and tree.
    /// </summary>
    /// <param name="root">The second tree's root .editorconfig, in the words of <see cref="Expand" />.</param>
    /// <param name="child">The second tree's .editorconfig in the folder below.</param>
    [Theory]
    [InlineData("[*.cs] # # [*.cs] S #", "[*.cs] P")]
    [InlineData("[*] P # [*.cs] S #", "")]
    [InlineData("[*.cs] # P [*.cs] S #", "")]
    [InlineData("[*.cs] Q # [*.cs] S #", "")]
    [InlineData("[*.cs] P # [*.cs] # #", "[*.cs] # # # S")]
    [InlineData("[*.cs] P # [*] S #", "")]
    [InlineData("[*.cs] P # [*.cs] # S", "")]
    [InlineData("[*.cs] P # [*.cs] T #", "")]
    public void ADifferentOriginKeepsTheFindingsOfTwoTreesApart(string root, string child)
    {
        var first = FindingUnder("child/A.cs", Expand(BaseConfig), string.Empty);
        var second = FindingUnder("child/A.cs", Expand(root), Expand(child));
        var samePreference = string.CompareOrdinal(Describe(first.ResolvedFileRule.Preference), Describe(second.ResolvedFileRule.Preference)) == 0;
        var sameSeverity = string.CompareOrdinal(Describe(first.ResolvedFileRule.SeveritySource), Describe(second.ResolvedFileRule.SeveritySource)) == 0;

        var result = ReviewTwoTrees(first, Strictness.Standard, second, Strictness.Standard);

        Assert.NotEqual(samePreference, sameSeverity);
        Assert.Equal(2, result.Findings.Count);
        AssertFrom(result, result.Findings[0], first, "first");
        AssertFrom(result, result.Findings[1], second, "second");
    }

    /// <summary>
    /// Two trees whose files say the same, parsed apart, report one finding for both, under the stronger effect.
    /// </summary>
    /// <param name="first">The strictness of the first tree's review.</param>
    /// <param name="second">The strictness of the second.</param>
    /// <param name="expected">The effect of the one finding.</param>
    /// <param name="reported">The tree the finding is reported from.</param>
    [Theory]
    [InlineData(StrictnessPreset.Standard, StrictnessPreset.Standard, Severity.Warn, "first")]
    [InlineData(StrictnessPreset.Standard, StrictnessPreset.Strict, Severity.Block, "second")]
    [InlineData(StrictnessPreset.Strict, StrictnessPreset.Standard, Severity.Block, "first")]
    public void TheSameOriginsMergeTheFindingsOfTwoTrees(StrictnessPreset first, StrictnessPreset second, Severity expected, string reported)
    {
        var one = FindingUnder("child/A.cs", Expand(BaseConfig), string.Empty);
        var other = FindingUnder("child/A.cs", Expand(BaseConfig), string.Empty);

        var result = ReviewTwoTrees(one, Strictness.For(first), other, Strictness.For(second));

        var finding = Assert.Single(result.Findings);
        var rule = result.RuleOf(finding).File;

        Assert.Equal(expected, finding.Severity);
        Assert.Equal(expected, rule.Severity);
        Assert.Equal(".editorconfig:2 [*.cs] " + Option + "=false:silent", Describe(rule.Preference));
        Assert.Equal(".editorconfig:5 [*.cs] dotnet_diagnostic.IDE2000.severity=warning", Describe(rule.SeveritySource));
        Assert.Equal(reported, result.ReportedTrees[finding]);
        Assert.Equal(new string[] { "first", "second" }, result.FindingTrees[finding]);
    }

    private static void AssertFrom(ReviewResult result, Finding finding, Finding source, string tree)
    {
        var rule = result.RuleOf(finding).File;

        Assert.Equal(Describe(source.ResolvedFileRule.Preference), Describe(rule.Preference));
        Assert.Equal(Describe(source.ResolvedFileRule.SeveritySource), Describe(rule.SeveritySource));
        Assert.Equal(tree, result.ReportedTrees[finding]);
        Assert.Equal(new string[] { tree }, result.FindingTrees[finding]);
    }

    /// <summary>Reviews one finding of the same place in each of two trees, as a push of two refs does.</summary>
    private static ReviewResult ReviewTwoTrees(Finding first, Strictness firstStrictness, Finding second, Strictness secondStrictness)
    {
        var run = new ReviewRun { Tree = "first" };

        run.AddFindings(new Finding[] { first });
        run.ApplyPolicies(firstStrictness);

        run.Tree = "second";
        run.AddFindings(new Finding[] { second });
        run.ApplyPolicies(secondStrictness);

        return run.ToResult(TimeSpan.Zero);
    }

    /// <summary>
    /// Writes a file from short words: P and Q are two values of the preference, S and T two keys of the severity,
    /// "#" is a comment line and a section header stands for itself.
    /// </summary>
    private static string Expand(string words)
    {
        var text = string.Empty;
        var remaining = words.AsSpan();

        foreach(var range in remaining.Split(' '))
        {
            text += LineFor(remaining[range].ToString()) + "\n";
        }

        return text;
    }

    private static string LineFor(string word)
    {
        if(string.CompareOrdinal(word, "P") == 0)
            return Option + " = false:silent";

        if(string.CompareOrdinal(word, "Q") == 0)
            return Option + " = false:suggestion";

        if(string.CompareOrdinal(word, "S") == 0)
            return "dotnet_diagnostic.IDE2000.severity = warning";

        if(string.CompareOrdinal(word, "T") == 0)
            return "dotnet_analyzer_diagnostic.category-Style.severity = warning";

        return word;
    }

    /// <summary>
    /// Deleting the statement between two blank lines makes the run count; an edit of a line beside it does not.
    /// </summary>
    [Fact]
    public void OnlyAChangeInsideTheRunTouchesTheFinding()
    {
        var finding = FindingIn("A.cs", "warning");

        Assert.Single(KeptAfter(LineRange.ForRemovalAfter(6), finding));
        Assert.Empty(KeptAfter(LineRange.ForLines(5, 5), finding));
        Assert.Empty(KeptAfter(LineRange.ForLines(8, 8), finding));
    }

    /// <summary>
    /// A change to the second modifier, on the line below the one marked, is about the modifiers; a change in the body of
    /// the namespace is not about the namespace.
    /// </summary>
    [Fact]
    public void AChangeKeepsTheFindingsItReaches()
    {
        var findings = new List<Finding>(OrderFindings(10)).ToArray();

        Assert.Equal(new string[] { "IDE0161" }, IdsOf(KeptAfter(LineRange.ForLines(1, 1), findings)));
        Assert.Equal(new string[] { "IDE0036" }, IdsOf(KeptAfter(LineRange.ForLines(6, 6), findings)));
        Assert.Empty(KeptAfter(LineRange.ForLines(8, 8), findings));
    }

    private static IReadOnlyList<Finding> KeptAfter(LineRange change, params Finding[] findings)
    {
        var file = new ChangedFile { Path = "A.cs", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { change } };

        return ReachFilter.Keep(findings, file);
    }
}