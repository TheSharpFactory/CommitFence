using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A changed file of the working folder whose text the caller read once: that text is what the analysis judges, as the file
/// at its place in the working folder with its name, its folder and its project, what the allow comments are read from and
/// what the quoted lines come from; the file is never opened again, and the findings are kept to the lines of the change
/// under the file's own path. A file named on the command line and a file judged as git holds it are reviewed as before.
/// </summary>
public sealed class UnstagedCapturedSourceTests
{
    private static string ExamplePath { get; } = "src/Example.cs";

    private static string ExampleName { get; } = "Example.cs";

    private static string OrderPath { get; } = "src/Order.cs";

    private static string GitNoteStart { get; } = "1 file was judged as git holds it";

    private static string NoFileNameNote { get; } = "no file name";

    private static string NamedLikeFile { get; } = /*lang=json,strict*/ """
        {
            "id": "NAMED",
            "language": "csharp",
            "for": "class",
            "severity": "block",
            "title": "A class is named like its file",
            "require": { "isNamedLikeFile": true }
        }
        """;

    private static string InJsonContexts { get; } = /*lang=json,strict*/ """
        {
            "id": "CONTEXTS",
            "language": "csharp",
            "for": "class",
            "severity": "block",
            "title": "A JsonSerializerContext lives in the JsonContexts folder",
            "where": { "baseTypes": { "matches": "*JsonSerializerContext*" } },
            "require": { "folderInProject": "/JsonContexts" }
        }
        """;

    private static string SignBadAllowed { get; } = """
        public int Sign(int x)
        {
            // commitfence:allow TEAM010: kept as the generator wrote it
            if(x > 0)
            {
                return 1;
            }

            return 0;
        }
        """;

    private static string Broken { get; } = "namespace Demo;\n\npublic class Broken {\n";

    /// <summary>
    /// The file on disk is clean and the text read from it earlier breaks the rule: the breach of that text is reported, at
    /// its line, under the file's path, quoted from that text; the analysis was asked about that text as the file at its full
    /// path, never as code with no file and never to read the file, and the file is never opened.
    /// </summary>
    [Fact]
    public void TheCapturedTextIsJudgedAsTheNamedFileAndTheFileOnDiskIsNeverOpened()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);

            workspace.Write(ExamplePath, ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignOk));

            var result = workspace.ReviewCaptured(ExamplePath, captured, SignChange(captured));

            var finding = Assert.Single(result.Findings);

            Assert.Equal("TEAM010", finding.RuleId);
            Assert.Equal(ExamplePath, finding.File);
            Assert.Equal(ReviewSources.LineOf(captured, "if(x > 0)"), finding.Line);
            Assert.Equal(captured, result.SourceOf(finding));
            Assert.Equal(0, workspace.FileSystem.OpensOf(ExampleName));
            Assert.Empty(workspace.Analysis.FilesAnalyzed);
            Assert.Empty(workspace.Analysis.FragmentsAnalyzed);
            Assert.Equal(FullFile(workspace.Full(ExamplePath)), FullFile(Assert.Single(workspace.Analysis.CapturedFiles)));
            Assert.Equal(captured, Assert.Single(workspace.Analysis.CapturedTexts));
        }
    }

    /// <summary>
    /// The text read earlier is clean and the file on disk was broken afterwards: what was read is what is judged, so
    /// nothing is reported and the file is reviewed.
    /// </summary>
    [Fact]
    public void ACleanCaptureIsCleanWhateverTheDiskNowHolds()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignOk);

            workspace.Write(ExamplePath, ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad));

            var result = workspace.ReviewCaptured(ExamplePath, captured, SignChange(captured));

            Assert.Empty(result.Findings);
            Assert.Equal(CoverageStatus.Reviewed, CoverageOf(result, ExamplePath).Status);
            Assert.Equal(0, workspace.FileSystem.OpensOf(ExampleName));
        }
    }

    /// <summary>
    /// The rule that reads the class's file name judges the captured text by the real file's name, as the review of the
    /// named file on disk with the same text does; it is never left unjudged, and what the disk holds does not count.
    /// </summary>
    [Fact]
    public void TheFileNameRuleJudgesTheCaptureAsItJudgesTheNamedFile()
    {
        using(var workspace = new Workspace(NamedLikeFile))
        {
            var wrong = ReviewSources.Class("Invoice", ReviewSources.Add);
            var right = ReviewSources.Class("Order", ReviewSources.Add);

            workspace.Write(OrderPath, right);

            var overClean = workspace.ReviewCaptured(OrderPath, wrong, WholeChange(OrderPath, wrong));
            var cleanCapture = workspace.ReviewCaptured(OrderPath, right, WholeChange(OrderPath, right));

            workspace.Write(OrderPath, wrong);

            var named = workspace.Review(new FileToReview(OrderPath, workspace.Full(OrderPath)) { Change = WholeChange(OrderPath, wrong) });
            var overWrong = workspace.ReviewCaptured(OrderPath, right, WholeChange(OrderPath, right));

            var expected = Assert.Single(named.Findings);
            var actual = Assert.Single(overClean.Findings);

            Assert.Equal("NAMED", actual.RuleId);
            Assert.Equal(expected.RuleId, actual.RuleId);
            Assert.Equal(expected.File, actual.File);
            Assert.Equal(expected.Line, actual.Line);
            Assert.Equal(expected.Column, actual.Column);
            Assert.Equal(OrderPath, actual.File);
            Assert.Empty(cleanCapture.Findings);
            Assert.Empty(overWrong.Findings);
            Assert.DoesNotContain(NoFileNameNote, overClean.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The rule that reads the class's folder inside its project judges the captured text by the real file's folder and the
    /// project found beside it in the working folder: found outside the JsonContexts folder and not inside it, as for the
    /// named files on disk.
    /// </summary>
    [Fact]
    public void TheFolderRuleJudgesTheCaptureByItsFolderInItsProject()
    {
        using(var workspace = new Workspace(InJsonContexts))
        {
            var context = ReviewSources.ClassWith("public partial class AppContext : JsonSerializerContext");
            var outside = "src/AppContext.cs";
            var inside = "src/JsonContexts/AppContext.cs";

            workspace.Write("src/Demo.csproj", ReviewSources.ProjectFile + "\n");
            workspace.Write(outside, ReviewSources.Class("AppContext"));
            workspace.Write(inside, ReviewSources.Class("AppContext"));

            var capturedOutside = workspace.ReviewCaptured(outside, context, WholeChange(outside, context));
            var capturedInside = workspace.ReviewCaptured(inside, context, WholeChange(inside, context));

            workspace.Write(outside, context);
            workspace.Write(inside, context);

            var namedOutside = workspace.Review(new FileToReview(outside, workspace.Full(outside)) { Change = WholeChange(outside, context) });
            var namedInside = workspace.Review(new FileToReview(inside, workspace.Full(inside)) { Change = WholeChange(inside, context) });

            var expected = Assert.Single(namedOutside.Findings);
            var actual = Assert.Single(capturedOutside.Findings);

            Assert.Equal("CONTEXTS", actual.RuleId);
            Assert.Equal(outside, actual.File);
            Assert.Equal(expected.Line, actual.Line);
            Assert.Empty(capturedInside.Findings);
            Assert.Empty(namedInside.Findings);
        }
    }

    /// <summary>
    /// The file is gone from the disk since its text was read: the text is still judged under the file's path, with the
    /// rules that read its name, and nothing is opened.
    /// </summary>
    [Fact]
    public void ACaptureWhoseFileIsGoneIsStillJudgedByItsName()
    {
        using(var workspace = new Workspace(NamedLikeFile))
        {
            var wrong = ReviewSources.Class("Invoice", ReviewSources.Add);

            var result = workspace.ReviewCaptured(OrderPath, wrong, WholeChange(OrderPath, wrong));

            Assert.False(File.Exists(workspace.Full(OrderPath)));
            Assert.Equal(OrderPath, Assert.Single(result.Findings).File);
            Assert.Equal(CoverageStatus.Reviewed, CoverageOf(result, OrderPath).Status);
            Assert.Equal(0, workspace.FileSystem.OpensOf("Order.cs"));
        }
    }

    /// <summary>
    /// A captured text that does not parse fails the file with the same reason as the named file with that text on disk,
    /// even when the disk now holds a clean file.
    /// </summary>
    [Fact]
    public void ABrokenCaptureFailsAsTheBrokenNamedFileDoes()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            workspace.Write(ExamplePath, ReviewSources.Class("Example", ReviewSources.SignOk));

            var captured = workspace.ReviewCaptured(ExamplePath, Broken, WholeChange(ExamplePath, Broken));

            workspace.Write(ExamplePath, Broken);

            var named = workspace.Review(new FileToReview(ExamplePath, workspace.Full(ExamplePath)) { Change = WholeChange(ExamplePath, Broken) });

            var failed = CoverageOf(captured, ExamplePath);

            Assert.Equal(CoverageStatus.Failed, failed.Status);
            Assert.StartsWith("does not parse at line", failed.Reason, StringComparison.Ordinal);
            Assert.Equal(CoverageOf(named, ExamplePath).Reason, failed.Reason);
            Assert.Empty(captured.Findings);
        }
    }

    /// <summary>
    /// An analysis that does not judge a file's text under the file's name refuses it: the file fails with that reason and
    /// is never judged as code with no file.
    /// </summary>
    [Fact]
    public void AnAnalysisWithoutTheNamedCaptureFailsTheFileAndNeverFallsBackToAFragment()
    {
        using(var workspace = new Workspace(ReviewSources.Team010, false))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);

            var result = workspace.ReviewCaptured(ExamplePath, captured, SignChange(captured));

            var failed = CoverageOf(result, ExamplePath);

            Assert.Empty(result.Findings);
            Assert.Equal(CoverageStatus.Failed, failed.Status);
            Assert.StartsWith("not judged: ", failed.Reason, StringComparison.Ordinal);
            Assert.Empty(workspace.Analysis.FragmentsAnalyzed);
            Assert.Empty(workspace.Analysis.FilesAnalyzed);
        }
    }

    /// <summary>
    /// The allow comment is in the text read earlier and not in the file on disk: the comment of that text sets the finding
    /// aside.
    /// </summary>
    [Fact]
    public void AnAllowCommentOfTheCaptureSetsTheFindingAside()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.Add, SignBadAllowed);

            workspace.Write(ExamplePath, ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad));

            var result = workspace.ReviewCaptured(ExamplePath, captured, SignChange(captured));

            Assert.Empty(result.Findings);

            var exempted = Assert.Single(result.ExemptedFindings);

            Assert.Equal("TEAM010", exempted.Finding.RuleId);
            Assert.Equal(ReviewSources.LineOf(captured, "commitfence:allow"), exempted.CommentLine);
        }
    }

    /// <summary>
    /// A breach outside the lines of the change is not reported: the change keeps the findings to what it touched.
    /// </summary>
    [Fact]
    public void ABreachOutsideTheChangedLinesIsNotReported()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);
            var addLine = ReviewSources.LineOf(captured, "public int Add");
            var change = Modified(ExamplePath, LineRange.ForLines(addLine, addLine + 3));

            workspace.Write(ExamplePath, captured);

            var result = workspace.ReviewCaptured(ExamplePath, captured, change);

            Assert.Empty(result.Findings);
            Assert.Equal(CoverageStatus.Reviewed, CoverageOf(result, ExamplePath).Status);
        }
    }

    /// <summary>
    /// A path written with backslashes is reported with forward slashes; the project is the one beside the file in the working
    /// folder; the review says nothing of git and adds no note of code judged with no file name.
    /// </summary>
    [Fact]
    public void TheCaptureIsReportedUnderItsPathWithItsProjectAndNoNote()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);

            workspace.Write("src/Demo.csproj", ReviewSources.ProjectFile + "\n");
            workspace.Write(ExamplePath, captured);

            var result = workspace.ReviewCaptured("src\\Example.cs", captured, SignChange(captured));

            Assert.Equal(ExamplePath, Assert.Single(result.Findings).File);
            Assert.Equal(CoverageStatus.Reviewed, CoverageOf(result, ExamplePath).Status);
            Assert.Equal(FullFolder(workspace.Full("src")), FullFolder(Assert.Single(workspace.Analysis.Projects).Folder));
            Assert.DoesNotContain(GitNoteStart, result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain(NoFileNameNote, result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The named way in takes only a file that holds the text read from the working folder and its change, and no text
    /// from git.
    /// </summary>
    [Fact]
    public void TheCapturedWayInRefusesAFileThatIsNotACapture()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var captured = ReviewSources.Class("Example", ReviewSources.SignOk);
            var change = SignChange(captured);
            var full = workspace.Full(ExamplePath);
            var named = new FileToReview(ExamplePath, full) { Change = change };
            var fromGit = new FileToReview(ExamplePath, full) { Change = change, TextFromGit = captured, TextFromWorkingFolder = captured };
            var noChange = new FileToReview(ExamplePath, full) { TextFromWorkingFolder = captured };

            Assert.Throws<ArgumentException>(workspace.CapturedReviewOf(named));
            Assert.Throws<ArgumentException>(workspace.CapturedReviewOf(fromGit));
            Assert.Throws<ArgumentException>(workspace.CapturedReviewOf(noChange));
            Assert.Throws<ArgumentNullException>(NoChangeCapture);
        }
    }

    /// <summary>
    /// A file named on the command line is still read from disk and judged as a file.
    /// </summary>
    [Fact]
    public void ANamedFileIsStillJudgedAsTheFileOnDisk()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var onDisk = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);

            workspace.Write(ExamplePath, onDisk);

            var result = workspace.Review(new FileToReview(ExamplePath, workspace.Full(ExamplePath)));

            Assert.Equal(ReviewSources.LineOf(onDisk, "if(x > 0)"), Assert.Single(result.Findings).Line);
            Assert.Equal(FullFile(workspace.Full(ExamplePath)), FullFile(Assert.Single(workspace.Analysis.FilesAnalyzed)));
            Assert.Empty(workspace.Analysis.FragmentsAnalyzed);
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// A file judged as git holds it is still judged from that text as code with no file, with the note that says so, and
    /// the file on disk is not opened.
    /// </summary>
    [Fact]
    public void AFileFromGitIsStillJudgedAsGitHoldsIt()
    {
        using(var workspace = new Workspace(ReviewSources.Team010))
        {
            var inGit = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);

            workspace.Write(ExamplePath, ReviewSources.Class("Example", ReviewSources.SignOk));

            var file = new FileToReview(ExamplePath, workspace.Full(ExamplePath)) { Change = SignChange(inGit), TextFromGit = inGit };
            var result = workspace.Review(file);

            Assert.Equal(ReviewSources.LineOf(inGit, "if(x > 0)"), Assert.Single(result.Findings).Line);
            Assert.Equal(inGit, Assert.Single(workspace.Analysis.FragmentsAnalyzed));
            Assert.Empty(workspace.Analysis.CapturedFiles);
            Assert.Equal(0, workspace.FileSystem.OpensOf(ExampleName));
            Assert.Contains(GitNoteStart, result.Summary, StringComparison.Ordinal);
        }
    }

    private static void NoChangeCapture()
    {
        FileToReview.CapturedFromWorkingFolder(ExamplePath, ExamplePath, null, string.Empty);
    }

    private static ChangedFile SignChange(string source)
    {
        var start = ReviewSources.LineOf(source, "public int Sign");

        return Modified(ExamplePath, LineRange.ForLines(start, start + 9));
    }

    private static ChangedFile WholeChange(string path, string source)
    {
        var lines = 1;

        foreach(var character in source)
        {
            if(character == '\n')
                lines++;
        }

        return Modified(path, LineRange.ForLines(1, lines));
    }

    private static ChangedFile Modified(string path, LineRange lines)
    {
        return new ChangedFile { Path = path, Language = "csharp", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { lines } };
    }

    private static Coverage CoverageOf(ReviewResult result, string what)
    {
        foreach(var entry in result.Coverage)
        {
            if(string.CompareOrdinal(entry.What, what) == 0)
                return entry;
        }

        Assert.Fail("no coverage for " + what);

        return null;
    }

    private static string FullFolder(string folder)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
    }

    private static string FullFile(string file)
    {
        return Path.GetFullPath(file);
    }

    /// <summary>
    /// A temporary working folder with the real C# language and analysis, a file system that counts what it opens, and an
    /// analysis that records how it was asked.
    /// </summary>
    private sealed class Workspace : IDisposable
    {
        private readonly FileReviewer _reviewer;
        private readonly IReadOnlyList<RuleDefinition> _rules;

        public Workspace(string rule)
            : this(rule, true)
        {
        }

        public Workspace(string rule, bool judgesNamedCaptures)
        {
            Folder = Path.Combine(TestPaths.Temp, "cf-captured-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);

            FileSystem = new CountingFileSystem();
            Analysis = new RecordingAnalysis(new CSharpCodeAnalysis(), judgesNamedCaptures);

            var languages = new List<ILanguage> { new CSharpLanguage(new NoProcessRunner(), FileSystem) };

            _rules = new SettingsReader(languages).Read(ReviewSources.Settings(rule)).ActiveRules;
            _reviewer = new FileReviewer(FileSystem, languages, new ICodeAnalysis[] { Analysis });
        }

        public string Folder { get; }

        public CountingFileSystem FileSystem { get; }

        public RecordingAnalysis Analysis { get; }

        public string Full(string path)
        {
            return Path.Combine(Folder, path.Replace('/', Path.DirectorySeparatorChar));
        }

        public void Write(string path, string text)
        {
            var full = Full(path);

            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, text);
        }

        /// <summary>
        /// Reviews the text read earlier from the working folder through the captured way in, for a review of unstaged
        /// changes.
        /// </summary>
        public ReviewResult ReviewCaptured(string reportedPath, string captured, ChangedFile change)
        {
            var file = FileToReview.CapturedFromWorkingFolder(reportedPath, Full(reportedPath.Replace('\\', '/')), change, captured);
            var run = new ReviewRun { Scope = ScopeKind.Unstaged };

            _reviewer.ReviewCapturedWorkingFile(file, _rules, run, Folder);

            return run.ToResult(TimeSpan.Zero);
        }

        /// <summary>
        /// Reviews the file through the ordinary way in, as a review of named files or of a git tree does.
        /// </summary>
        public ReviewResult Review(FileToReview file)
        {
            var run = new ReviewRun();

            _reviewer.Review(file, _rules, run, Folder);

            return run.ToResult(TimeSpan.Zero);
        }

        public Action CapturedReviewOf(FileToReview file)
        {
            return new CapturedReviewCall(_reviewer, file, _rules, Folder).Run;
        }

        public void Dispose()
        {
            Directory.Delete(Folder, true);
        }
    }

    /// <summary>
    /// One call of the captured way in, kept to be made later.
    /// </summary>
    private sealed class CapturedReviewCall
    {
        private readonly FileReviewer _reviewer;
        private readonly FileToReview _file;
        private readonly IReadOnlyList<RuleDefinition> _rules;
        private readonly string _folder;

        public CapturedReviewCall(FileReviewer reviewer, FileToReview file, IReadOnlyList<RuleDefinition> rules, string folder)
        {
            _reviewer = reviewer;
            _file = file;
            _rules = rules;
            _folder = folder;
        }

        public void Run()
        {
            _reviewer.ReviewCapturedWorkingFile(_file, _rules, new ReviewRun(), _folder);
        }
    }

    /// <summary>
    /// The real C# analysis, recording the files, the fragments and the named captures it was asked to judge and the projects
    /// it was given. Made to stand for an analysis written before named captures, it leaves them to the interface's answer.
    /// </summary>
    private sealed class RecordingAnalysis : ICodeAnalysis
    {
        private readonly ICodeAnalysis _inner;
        private readonly bool _judgesNamedCaptures;
        private readonly List<string> _files = new List<string>();
        private readonly List<string> _fragments = new List<string>();
        private readonly List<string> _capturedFiles = new List<string>();
        private readonly List<string> _capturedTexts = new List<string>();
        private readonly List<ProjectContext> _projects = new List<ProjectContext>();

        public RecordingAnalysis(ICodeAnalysis inner, bool judgesNamedCaptures)
        {
            _inner = inner;
            _judgesNamedCaptures = judgesNamedCaptures;
        }

        public IReadOnlyList<string> FilesAnalyzed
        {
            get { return _files; }
        }

        public IReadOnlyList<string> FragmentsAnalyzed
        {
            get { return _fragments; }
        }

        public IReadOnlyList<string> CapturedFiles
        {
            get { return _capturedFiles; }
        }

        public IReadOnlyList<string> CapturedTexts
        {
            get { return _capturedTexts; }
        }

        public IReadOnlyList<ProjectContext> Projects
        {
            get { return _projects; }
        }

        public string LanguageId
        {
            get { return _inner.LanguageId; }
        }

        public bool JudgesFile(string path)
        {
            return _inner.JudgesFile(path);
        }

        public string WhyNotJudgedAlone(RuleDefinition rule)
        {
            return _inner.WhyNotJudgedAlone(rule);
        }

        public bool HasCodeSwitchedBySymbols(string code)
        {
            return _inner.HasCodeSwitchedBySymbols(code);
        }

        public ProjectContext ReadProject(string folder, IReadOnlyList<ProjectFileText> files)
        {
            return _inner.ReadProject(folder, files);
        }

        public FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
        {
            return _inner.AnalyzeFolder(folder, project, above, rules);
        }

        public IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            _files.Add(file);
            _projects.Add(project);

            return _inner.AnalyzeFile(file, project, rules);
        }

        public IReadOnlyList<Finding> AnalyzeFile(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            if(!_judgesNamedCaptures)
                return DefaultNamedCapture(file, text, project, rules);

            _capturedFiles.Add(file);
            _capturedTexts.Add(text);
            _projects.Add(project);

            return _inner.AnalyzeFile(file, text, project, rules);
        }

        public IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            _fragments.Add(code);
            _projects.Add(project);

            return _inner.AnalyzeFragment(code, project, rules);
        }

        public IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
        {
            return _inner.JudgeFragment(code, rule);
        }

        public IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule)
        {
            return _inner.JudgeFile(file, project, rule);
        }

        public bool CanFix(RuleDefinition rule)
        {
            return _inner.CanFix(rule);
        }

        public FixedCode FixFile(CodeToFix code, RuleDefinition rule)
        {
            return _inner.FixFile(code, rule);
        }

        // what an analysis that does not implement the named capture answers: the interface's own body
        private static IReadOnlyList<Finding> DefaultNamedCapture(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            var older = (ICodeAnalysis)new WithoutNamedCapture();

            return older.AnalyzeFile(file, text, project, rules);
        }
    }

    /// <summary>
    /// An analysis written before the named capture: it answers nothing else in these tests.
    /// </summary>
    private sealed class WithoutNamedCapture : ICodeAnalysis
    {
        public string LanguageId
        {
            get { return "csharp"; }
        }

        public bool JudgesFile(string path)
        {
            throw new NotSupportedException();
        }

        public string WhyNotJudgedAlone(RuleDefinition rule)
        {
            throw new NotSupportedException();
        }

        public bool HasCodeSwitchedBySymbols(string code)
        {
            throw new NotSupportedException();
        }

        public ProjectContext ReadProject(string folder, IReadOnlyList<ProjectFileText> files)
        {
            throw new NotSupportedException();
        }

        public FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule)
        {
            throw new NotSupportedException();
        }

        public bool CanFix(RuleDefinition rule)
        {
            throw new NotSupportedException();
        }

        public FixedCode FixFile(CodeToFix code, RuleDefinition rule)
        {
            throw new NotSupportedException();
        }
    }
}