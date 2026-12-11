using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The review of unstaged changes, file by file: only the changed files git names are read, once, and judged as the files
/// at their place; a file whose change two discoveries did not see alike, that lies behind a link or outside the repository,
/// or whose text cannot carry git's line numbers is not judged, and the others still are.
/// </summary>
public sealed class UnstagedFileReviewTests
{
    private static string OrderPath { get; } = "src/Order.cs";

    private static string SiblingPath { get; } = "src/Sibling.cs";

    private static string NewPath { get; } = "src/New.cs";

    private static string ChangedWhileRead { get; } = "not judged: it changed while the review read it; review again";

    private static string MethodA { get; } = "public int A(int x)\n{\n    return x;\n}\n";

    private static string MethodB { get; } = "public int B(int x)\n{\n    return x + 1;\n}\n";

    private static string MethodC { get; } = "public int C(int x)\n{\n    return x + 2;\n}\n";

    private static string Order { get; } = ReviewSources.Class("Order", MethodA, MethodB, MethodC);

    /// <summary>
    /// Method A breaks the method rule and is unchanged, B was staged, only C was edited afterwards, and an unchanged sibling
    /// breaks the rule too: only C is reported, the file is analyzed once as the named file from the text read once, and
    /// the sibling is never opened nor analyzed; nothing but the changed file has coverage, and the review ran from a folder
    /// below the top of the repository.
    /// </summary>
    [Fact]
    public void OnlyTheUnstagedMethodIsReportedAndTheUnchangedSiblingIsNeverAnalyzed()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(OrderPath, Order);
            workspace.Write(SiblingPath, ReviewSources.Class("Sibling", MethodA));
            workspace.Write("src/Demo.csproj", ReviewSources.ProjectFile);
            workspace.Changes.Answer(Discovery("index", Modified(OrderPath, MethodLines(Order, "public int C"))));

            var result = workspace.ReviewFrom("src");

            var finding = Assert.Single(result.Findings);

            Assert.Equal("DOC1", finding.RuleId);
            Assert.Equal(OrderPath, finding.File);
            Assert.Equal(ReviewSources.LineOf(Order, "public int C"), finding.Line);
            Assert.Equal(Order, result.SourceOf(finding));
            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.Equal(ScopeKind.Unstaged, result.Scope);
            Assert.Equal(new string[] { OrderPath }, CoveredPaths(result));
            Assert.Equal(new string[] { workspace.Full(OrderPath) }, workspace.Analysis.CapturedFiles);
            Assert.Equal(new string[] { Order }, workspace.Analysis.CapturedTexts);
            Assert.Equal(0, workspace.Analysis.OtherCalls);
            Assert.Equal(1, workspace.FileSystem.OpensOf("Order.cs"));
            Assert.Equal(0, workspace.FileSystem.OpensOf("Sibling.cs"));
            Assert.Equal(2, workspace.Changes.Reads);
            Assert.False(result.IsAddedFile(OrderPath));
        }
    }

    /// <summary>
    /// A new file is judged whole, each breach once, and recorded as added; a move seen as a deletion and an addition judges
    /// the destination once and never reads the deleted path; a file of no known language is counted in a note, and a note
    /// of the discovery reaches the result.
    /// </summary>
    [Fact]
    public void ANewFileIsJudgedWholeAndRecordedAsAddedAndADeletedFileIsNeverRead()
    {
        using(var workspace = new Workspace())
        {
            var created = ReviewSources.Class("New", MethodA, MethodB);
            var notes = new string[] { "1 changed link was not followed." };

            workspace.Write(NewPath, created);
            workspace.Write("notes.txt", "a note");
            workspace.Changes.Answer(UnstagedChangeList.Found("index", new ChangedFile[] { Added(NewPath), Deleted("src/Old.cs"), Unknown("notes.txt") }, NoFingerprints(), notes));

            var result = workspace.Review();

            Assert.Equal(new int?[] { ReviewSources.LineOf(created, "public int A"), ReviewSources.LineOf(created, "public int B") }, FindingLines(result));
            Assert.True(result.IsAddedFile(NewPath));
            Assert.False(result.IsAddedFile("src/Old.cs"));
            Assert.Equal(new string[] { NewPath }, CoveredPaths(result));
            Assert.Equal(0, workspace.FileSystem.OpensOf("Old.cs"));
            Assert.Equal(0, workspace.FileSystem.OpensOf("notes.txt"));
            Assert.Contains("1 changed link was not followed.", result.Summary, StringComparison.Ordinal);
            Assert.Contains("1 changed file of no known language was not looked at.", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// In a changed tracked file a finding with no reach is kept at file scope, and one whose reach is the whole file is kept;
    /// a finding of an artifact the change did not touch is dropped, never widened to the whole file.
    /// </summary>
    [Fact]
    public void ANoReachOrWholeFileFindingIsKeptAndAnUntouchedArtifactIsNotWidened()
    {
        using(var workspace = new Workspace())
        {
            var changed = MethodLines(Order, "public int C");
            var untouched = MethodLines(Order, "public int A");

            workspace.Write(OrderPath, Order);
            workspace.Analysis.Scripted = new Finding[]
            {
                Scripted("NOREACH", 2, null),
                Scripted("WHOLE", 1, new ArtifactReach(new SourceSpan(1, 1, 20, 1), Array.Empty<SourceSpan>(), null) { IsWholeFile = true }),
                Scripted("OUTSIDE", untouched.StartLine, ArtifactReach.OfSpan(new SourceSpan(untouched.StartLine, 5, untouched.EndLine, 5))),
                Scripted("INSIDE", changed.StartLine, ArtifactReach.OfSpan(new SourceSpan(changed.StartLine, 5, changed.EndLine, 5)))
            };
            workspace.Changes.Answer(Discovery("index", Modified(OrderPath, changed)));

            var result = workspace.Review();

            Assert.Equal(new string[] { "WHOLE", "NOREACH", "INSIDE" }, RuleIds(result));
            Assert.Equal(ReviewOutcome.Warned, result.Outcome);
        }
    }

    /// <summary>
    /// Nothing unstaged is an explicit empty result: clean, of the unstaged scope, with no settings read, no file opened and
    /// one discovery.
    /// </summary>
    [Fact]
    public void NoChangeIsAnEmptyCleanResult()
    {
        using(var workspace = new Workspace(false))
        {
            workspace.Changes.Answer(Discovery("index"));

            var result = workspace.Review();

            Assert.Equal(ReviewOutcome.Clean, result.Outcome);
            Assert.Equal(ScopeKind.Unstaged, result.Scope);
            Assert.Empty(result.Coverage);
            Assert.Contains("No unstaged change to review.", result.Summary, StringComparison.Ordinal);
            Assert.Equal(1, workspace.Changes.Reads);
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// A change to the settings file alone judges no file but reads the settings strictly: broken JSON stops the review, and
    /// valid settings give an empty clean result.
    /// </summary>
    [Fact]
    public void AChangeOfTheSettingsAloneReadsThemStrictly()
    {
        using(var workspace = new Workspace())
        {
            workspace.Changes.Answer(Discovery("index", Unknown("commitfence.json")));

            var clean = workspace.Review();

            workspace.Write("commitfence.json", "{ \"rules\": [ ");

            Assert.Throws<SettingsException>(workspace.ReviewAction());
            Assert.Equal(ReviewOutcome.Clean, clean.Outcome);
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// An unmerged index, or git that cannot be run, makes the review incomplete before any file is read.
    /// </summary>
    [Fact]
    public void AFailedDiscoveryIsIncompleteBeforeAnyFileIsRead()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(OrderPath, Order);
            workspace.Changes.Answer(UnstagedChangeList.Unmerged(new string[] { "src/Conflict.cs" }));

            var unmerged = workspace.Review();

            workspace.Changes.Throw(new GitException("git could not be started"));

            var notRun = workspace.Review();

            Assert.Equal(ReviewOutcome.Incomplete, unmerged.Outcome);
            Assert.Contains("src/Conflict.cs", CoverageOf(unmerged, "review scope").Reason, StringComparison.Ordinal);
            Assert.Equal(ScopeKind.Unstaged, unmerged.Scope);
            Assert.Equal(ReviewOutcome.Incomplete, notRun.Outcome);
            Assert.Contains("git could not be started", CoverageOf(notRun, "review scope").Reason, StringComparison.Ordinal);
            Assert.Equal(0, workspace.FileSystem.OpensOf("Order.cs"));
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// A file whose change the second discovery sees otherwise is not judged and makes the review incomplete; a new file both
    /// discoveries saw alike is judged, its breach still blocks, and only it is recorded as added.
    /// </summary>
    [Fact]
    public void AFileThatChangesWhileReadIsNotJudgedAndTheOthersStillBlock()
    {
        using(var workspace = new Workspace())
        {
            var created = ReviewSources.Class("New", MethodA);

            workspace.Write(OrderPath, Order);
            workspace.Write(NewPath, created);
            workspace.Write("src/Late.cs", created);
            workspace.Changes.Answer(Fingerprinted("index", "before"), Fingerprinted("index", "after"));

            var result = workspace.Review();

            Assert.Equal(NewPath, Assert.Single(result.Findings).File);
            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.Equal(ChangedWhileRead, CoverageOf(result, OrderPath).Reason);
            Assert.Equal(new string[] { workspace.Full(NewPath) }, workspace.Analysis.CapturedFiles);
            Assert.True(result.IsAddedFile(NewPath));
            Assert.False(result.IsAddedFile("src/Late.cs"));
            Assert.Equal(ChangedWhileRead, CoverageOf(result, "src/Late.cs").Reason);
        }
    }

    /// <summary>A source that appears only at confirmation is reported incomplete and was never analyzed.</summary>
    [Fact]
    public void ASourceAddedWhileAnotherIsBeingCapturedNeedsAnotherReview()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(NewPath, "public class New { }");
            workspace.Changes.Answer(Discovery("index", Added(NewPath)), Discovery("index", Added(NewPath), Added("src/Late.cs")));

            var result = workspace.Review();

            Assert.Equal(ChangedWhileRead, CoverageOf(result, "src/Late.cs").Reason);
            Assert.False(result.IsAddedFile("src/Late.cs"));
            Assert.Equal(new string[] { workspace.Full(NewPath) }, workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// An index that changed between the two discoveries, or a second discovery that failed, judges nothing and records no
    /// added file.
    /// </summary>
    [Fact]
    public void AnIndexChangeOrAFailedSecondDiscoveryJudgesNothing()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(NewPath, ReviewSources.Class("New", MethodA));
            workspace.Changes.Answer(Discovery("index-1", Added(NewPath)), Discovery("index-2", Added(NewPath)));

            var indexChanged = workspace.Review();

            workspace.Changes.Answer(Discovery("index-1", Added(NewPath)), UnstagedChangeList.Failed("git stopped while it listed the changes"));

            var failedAgain = workspace.Review();

            Assert.Equal(ReviewOutcome.Incomplete, indexChanged.Outcome);
            Assert.Contains("the index changed", CoverageOf(indexChanged, "review scope").Reason, StringComparison.Ordinal);
            Assert.False(indexChanged.IsAddedFile(NewPath));
            Assert.Equal(ReviewOutcome.Incomplete, failedAgain.Outcome);
            Assert.Equal("git stopped while it listed the changes", CoverageOf(failedAgain, "review scope").Reason);
            Assert.False(failedAgain.IsAddedFile(NewPath));
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// A changed file that cannot be read fails its coverage, and the blocking finding of another file keeps the review
    /// blocked; a broken file fails as it does in any review.
    /// </summary>
    [Fact]
    public void AnUnreadableOrBrokenFileFailsAndAnotherBlockingFindingStillBlocks()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(NewPath, ReviewSources.Class("New", MethodA));
            workspace.Write("src/Broken.cs", "namespace Demo;\n\npublic class Broken {\n");
            workspace.Changes.Answer(Discovery("index", Modified("src/Gone.cs", LineRange.ForLines(1, 1)), Added("src/Broken.cs"), Added(NewPath)));

            var result = workspace.Review();

            Assert.Equal(NewPath, Assert.Single(result.Findings).File);
            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.StartsWith("cannot be read", CoverageOf(result, "src/Gone.cs").Reason, StringComparison.Ordinal);
            Assert.StartsWith("does not parse", CoverageOf(result, "src/Broken.cs").Reason, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Text with CRLF line breaks keeps git's line numbers: the edited method is reported at its line. A carriage return alone
    /// breaks a line the analysis counts and git does not, so the file is not judged.
    /// </summary>
    [Fact]
    public void CrlfKeepsGitsLinesAndALoneCarriageReturnIsNotJudged()
    {
        using(var workspace = new Workspace())
        {
            var crlf = Order.Replace("\n", "\r\n", StringComparison.Ordinal);
            var loneReturn = Order.Replace("    return x;\n", "    return x;\r", StringComparison.Ordinal);
            var changed = MethodLines(Order, "public int C");

            workspace.Write(OrderPath, crlf);
            workspace.Write("src/Mac.cs", loneReturn);
            workspace.Changes.Answer(Discovery("index", Modified("src/Mac.cs", changed), Modified(OrderPath, changed)));

            var result = workspace.Review();

            Assert.Equal(changed.StartLine, Assert.Single(result.Findings).Line);
            Assert.Equal(OrderPath, result.Findings[0].File);
            Assert.Contains("other than LF and CRLF", CoverageOf(result, "src/Mac.cs").Reason, StringComparison.Ordinal);
            Assert.Equal(new string[] { workspace.Full(OrderPath) }, workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// Git naming a line past the end of the text read, as a filter that adds lines would make it, leaves the file unjudged
    /// instead of laying the lines on other text.
    /// </summary>
    [Fact]
    public void ALinePastTheEndOfTheTextIsNotJudged()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(OrderPath, Order);
            workspace.Changes.Answer(Discovery("index", Modified(OrderPath, LineRange.ForLines(400, 410))));

            var result = workspace.Review();

            Assert.Equal(ReviewOutcome.Incomplete, result.Outcome);
            Assert.Contains("past the", CoverageOf(result, OrderPath).Reason, StringComparison.Ordinal);
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// A changed path behind a link to an unchanged file inside the repository, or to one outside it, is never followed: the
    /// file behind it is never opened nor analyzed. A path that climbs out of the repository is never read.
    /// </summary>
    [Fact]
    public void APathThroughALinkOrOutsideTheRepositoryIsNeverRead()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(SiblingPath, ReviewSources.Class("Sibling", MethodA));
            workspace.Write("src/Linked.cs", ReviewSources.Class("Linked", MethodA));
            workspace.Write("src/Away.cs", ReviewSources.Class("Away", MethodA));
            File.WriteAllText(Path.Combine(workspace.Folder, "Outside.cs"), ReviewSources.Class("Outside", MethodA));
            workspace.FileSystem.Answer("src/Linked.cs", new LinkedPath("src/Linked.cs", LinkKind.Inside, SiblingPath, "src/Linked.cs"));
            workspace.FileSystem.Answer("src/Away.cs", new LinkedPath("src/Away.cs", LinkKind.Outside, null, "src"));
            workspace.Changes.Answer(Discovery("index", Added("src/Linked.cs"), Added("src/Away.cs"), Added("../Outside.cs")));

            var result = workspace.Review();

            Assert.Empty(result.Findings);
            Assert.Equal(ReviewOutcome.Incomplete, result.Outcome);
            Assert.Contains("does not follow a link", CoverageOf(result, "src/Linked.cs").Reason, StringComparison.Ordinal);
            Assert.Contains("leads outside", CoverageOf(result, "src/Away.cs").Reason, StringComparison.Ordinal);
            Assert.Contains("inside the repository", CoverageOf(result, "../Outside.cs").Reason, StringComparison.Ordinal);
            Assert.Equal(0, workspace.FileSystem.OpensOf("Sibling.cs") + workspace.FileSystem.OpensOf("Linked.cs"));
            Assert.Equal(0, workspace.FileSystem.OpensOf("Away.cs") + workspace.FileSystem.OpensOf("Outside.cs"));
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// On the real file system: a changed path inside a linked folder that leads to an unchanged folder of the repository is
    /// never followed, and the unchanged file behind it is never opened.
    /// </summary>
    [Fact]
    public void AChangedPathInARealLinkedFolderIsNeverFollowed()
    {
        using(var workspace = new Workspace())
        {
            var link = workspace.Full("src/linked");

            workspace.Write("lib/Sibling.cs", ReviewSources.Class("Sibling", MethodA));
            Directory.CreateDirectory(workspace.Full("src"));

            if(!TestLink.TryFolderLink(link, workspace.Full("lib")))
                Assert.Skip("this machine does not let a program make a link to a folder");

            try
            {
                workspace.Changes.Answer(Discovery("index", Added("src/linked/Sibling.cs")));

                var result = workspace.Review();

                Assert.Contains("src/linked", CoverageOf(result, "src/linked/Sibling.cs").Reason, StringComparison.Ordinal);
                Assert.Equal(0, workspace.FileSystem.OpensOf("Sibling.cs"));
                Assert.Empty(workspace.Analysis.CapturedFiles);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A link that appears on the path while the file is read means the path changed: the file is not judged.
    /// </summary>
    [Fact]
    public void ALinkThatAppearsWhileTheFileIsReadIsAChangeWhileRead()
    {
        using(var workspace = new Workspace())
        {
            workspace.Write(NewPath, ReviewSources.Class("New", MethodA));
            workspace.FileSystem.AnswerAfterFirst(NewPath, new LinkedPath(NewPath, LinkKind.Inside, SiblingPath, NewPath));
            workspace.Changes.Answer(Discovery("index", Added(NewPath)));

            var result = workspace.Review();

            Assert.Equal(ChangedWhileRead, CoverageOf(result, NewPath).Reason);
            Assert.Empty(workspace.Analysis.CapturedFiles);
        }
    }

    /// <summary>
    /// Only a run of an unstaged review, neither quick nor of a whole folder, is taken.
    /// </summary>
    [Fact]
    public void ARunOfAnotherReviewIsRefused()
    {
        using(var workspace = new Workspace())
        {
            Assert.Throws<ArgumentException>(workspace.ReviewActionWith(new ReviewRun()));
            Assert.Throws<ArgumentException>(workspace.ReviewActionWith(new ReviewRun(false, true) { Scope = ScopeKind.Unstaged }));
            Assert.Equal(0, workspace.Changes.Reads);
        }
    }

    private static Finding Scripted(string ruleId, int line, ArtifactReach reach)
    {
        return new Finding
        {
            RuleId = ruleId,
            Source = FindingSource.CodeRule,
            Severity = Severity.Warn,
            Language = "csharp",
            File = OrderPath,
            Line = line,
            Column = 5,
            Message = "a finding of the test",
            Reach = reach
        };
    }

    private static LineRange MethodLines(string source, string header)
    {
        var start = ReviewSources.LineOf(source, header);

        return LineRange.ForLines(start, start + 3);
    }

    private static Dictionary<string, string> NoFingerprints()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal);
    }

    private static UnstagedChangeList Discovery(string index, params ChangedFile[] files)
    {
        return UnstagedChangeList.Found(index, files, NoFingerprints(), Array.Empty<string>());
    }

    private static UnstagedChangeList Fingerprinted(string index, string orderFingerprint)
    {
        var fingerprints = NoFingerprints();
        var order = Modified(OrderPath, MethodLines(Order, "public int C"));

        fingerprints[OrderPath] = orderFingerprint;
        fingerprints[NewPath] = "same";
        fingerprints["src/Late.cs"] = orderFingerprint;

        return UnstagedChangeList.Found(index, new ChangedFile[] { order, Added(NewPath), Added("src/Late.cs") }, fingerprints, Array.Empty<string>());
    }

    private static ChangedFile Modified(string path, LineRange lines)
    {
        return new ChangedFile { Path = path, Language = "csharp", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { lines } };
    }

    private static ChangedFile Added(string path)
    {
        return new ChangedFile { Path = path, Language = "csharp", Status = ChangeStatus.Added, ChangedLines = new LineRange[] { LineRange.ForWholeFile() } };
    }

    private static ChangedFile Deleted(string path)
    {
        return new ChangedFile { Path = path, Language = "csharp", Status = ChangeStatus.Deleted, ChangedLines = Array.Empty<LineRange>() };
    }

    private static ChangedFile Unknown(string path)
    {
        return new ChangedFile { Path = path, Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { LineRange.ForLines(1, 1) } };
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

    private static List<string> CoveredPaths(ReviewResult result)
    {
        var paths = new List<string>();

        foreach(var entry in result.Coverage)
        {
            paths.Add(entry.What);
        }

        return paths;
    }

    private static List<int?> FindingLines(ReviewResult result)
    {
        var lines = new List<int?>();

        foreach(var finding in result.Findings)
        {
            lines.Add(finding.Line);
        }

        return lines;
    }

    private static List<string> RuleIds(ReviewResult result)
    {
        var ids = new List<string>();

        foreach(var finding in result.Findings)
        {
            ids.Add(finding.RuleId);
        }

        return ids;
    }

    /// <summary>
    /// A temporary repository folder with the real C# language and analysis, a settings file with a rule about every
    /// method's documentation, a file system that counts what it opens and can answer links, a scripted discovery and an
    /// analysis that records how it was asked.
    /// </summary>
    private sealed class Workspace : IDisposable
    {
        private readonly UnstagedFileReview _review;

        public Workspace()
            : this(true)
        {
        }

        public Workspace(bool withSettings)
        {
            Folder = Path.Combine(TestPaths.Temp, "cf-unstaged-" + Guid.NewGuid().ToString("N"));
            WorkFolder = Path.Combine(Folder, "repository");
            Directory.CreateDirectory(WorkFolder);

            FileSystem = new LinkAnsweringFileSystem(WorkFolder);
            Analysis = new RecordingAnalysis(new CSharpCodeAnalysis());
            Changes = new ScriptedChanges();

            var languages = new List<ILanguage> { new CSharpLanguage(new NoProcessRunner(), FileSystem) };
            var settings = new SettingsInTree(FileSystem, new SettingsFile(FileSystem, new SettingsReader(languages)), FixedProduct.ProgramVersion);
            var parts = new ChangeSetReviewParts
            {
                Languages = languages,
                Settings = settings,
                FileReviewer = new FileReviewer(FileSystem, languages, new ICodeAnalysis[] { Analysis }),
                FileSystem = FileSystem
            };

            _review = new UnstagedFileReview(Changes, parts);

            if(withSettings)
                Write("commitfence.json", ReviewSources.Settings(ReviewSources.Documented));
        }

        public string Folder { get; }

        public string WorkFolder { get; }

        public LinkAnsweringFileSystem FileSystem { get; }

        public RecordingAnalysis Analysis { get; }

        public ScriptedChanges Changes { get; }

        public string Full(string path)
        {
            return Path.Combine(WorkFolder, path.Replace('/', Path.DirectorySeparatorChar));
        }

        public void Write(string path, string text)
        {
            var full = Full(path);

            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, text);
        }

        public ReviewResult Review()
        {
            return ReviewWith(new RepositoryLocation(WorkFolder, Path.Combine(WorkFolder, ".git")), NewRun());
        }

        /// <summary>
        /// Reviews as git found the repository from a folder below its top.
        /// </summary>
        public ReviewResult ReviewFrom(string folder)
        {
            var start = Full(folder);
            var repository = new RepositoryLocation(WorkFolder, Path.Combine(WorkFolder, ".git"), start, folder + "/");

            return ReviewWith(repository, NewRun());
        }

        public Action ReviewAction()
        {
            return new ReviewCall(this, NewRun()).Run;
        }

        public Action ReviewActionWith(ReviewRun run)
        {
            return new ReviewCall(this, run).Run;
        }

        public ReviewResult ReviewWith(RepositoryLocation repository, ReviewRun run)
        {
            _review.Review(new UnstagedReviewRequest(repository, null), run);

            return run.ToResult(TimeSpan.Zero, new ReviewedRepository { Repository = repository });
        }

        public void Dispose()
        {
            Directory.Delete(Folder, true);
        }

        private static ReviewRun NewRun()
        {
            return new ReviewRun { Scope = ScopeKind.Unstaged };
        }
    }

    /// <summary>
    /// One review of the workspace, kept to be made later.
    /// </summary>
    private sealed class ReviewCall
    {
        private readonly Workspace _workspace;
        private readonly ReviewRun _run;

        public ReviewCall(Workspace workspace, ReviewRun run)
        {
            _workspace = workspace;
            _run = run;
        }

        public void Run()
        {
            _workspace.ReviewWith(new RepositoryLocation(_workspace.WorkFolder, Path.Combine(_workspace.WorkFolder, ".git")), _run);
        }
    }

    /// <summary>
    /// The discoveries a test gives, in order; the last one is given again. It can be told to throw instead, and counts how
    /// often it was asked.
    /// </summary>
    private sealed class ScriptedChanges : IUnstagedChanges
    {
        private readonly Queue<UnstagedChangeList> _answers = new Queue<UnstagedChangeList>();
        private UnstagedChangeList _last;
        private Exception _failure;

        public int Reads { get; private set; }

        public void Answer(params UnstagedChangeList[] answers)
        {
            _answers.Clear();
            _failure = null;
            Reads = 0;

            foreach(var answer in answers)
            {
                _answers.Enqueue(answer);
            }
        }

        public void Throw(Exception failure)
        {
            _answers.Clear();
            _failure = failure;
            Reads = 0;
        }

        public UnstagedChangeList Read(RepositoryLocation repository, Func<string, string> languageOf)
        {
            Reads++;

            if(_failure != null)
                throw _failure;

            if(_answers.Count > 0)
                _last = _answers.Dequeue();

            return _last;
        }
    }

    /// <summary>
    /// The real file system, counting the files it opens, that answers given paths as passing through a link: from the first
    /// question, or only from the second one on.
    /// </summary>
    private sealed class LinkAnsweringFileSystem : IFileSystem
    {
        private readonly CountingFileSystem _inner = new CountingFileSystem();
        private readonly string _workFolder;
        private readonly Dictionary<string, LinkedPath> _answers = new Dictionary<string, LinkedPath>(StringComparer.Ordinal);
        private readonly Dictionary<string, LinkedPath> _laterAnswers = new Dictionary<string, LinkedPath>(StringComparer.Ordinal);
        private int _questions;

        public LinkAnsweringFileSystem(string workFolder)
        {
            _workFolder = workFolder;
        }

        public void Answer(string path, LinkedPath answer)
        {
            _answers[FullPathOf(path)] = answer;
        }

        public void AnswerAfterFirst(string path, LinkedPath answer)
        {
            _laterAnswers[FullPathOf(path)] = answer;
        }

        public int OpensOf(string fileName)
        {
            return _inner.OpensOf(fileName);
        }

        public IReadOnlyList<LinkedPath> FollowLinks(string folder, IReadOnlyList<string> paths)
        {
            var real = _inner.FollowLinks(folder, paths);
            var answers = new List<LinkedPath>(paths.Count);

            _questions++;

            for(var i = 0; i < paths.Count; i++)
            {
                var full = Path.GetFullPath(paths[i]);

                if(_answers.TryGetValue(full, out var given))
                {
                    answers.Add(given);
                }
                else if(_questions > 1 && _laterAnswers.TryGetValue(full, out var later))
                {
                    answers.Add(later);
                }
                else
                {
                    answers.Add(real[i]);
                }
            }

            return answers;
        }

        public bool IsLink(string path)
        {
            return ((IFileSystem)_inner).IsLink(path);
        }

        public bool FileExists(string path)
        {
            return _inner.FileExists(path);
        }

        public bool FolderExists(string path)
        {
            return _inner.FolderExists(path);
        }

        public string ReadAllText(string path)
        {
            return _inner.ReadAllText(path);
        }

        public Stream OpenRead(string path)
        {
            return _inner.OpenRead(path);
        }

        public void WriteAllText(string path, string content)
        {
            _inner.WriteAllText(path, content);
        }

        public void WriteNewFile(string path, string content)
        {
            _inner.WriteNewFile(path, content);
        }

        public void ReplaceFile(string source, string destination)
        {
            _inner.ReplaceFile(source, destination);
        }

        public void CreateFolder(string path)
        {
            _inner.CreateFolder(path);
        }

        public void DeleteFile(string path)
        {
            _inner.DeleteFile(path);
        }

        public void DeleteFolder(string path)
        {
            _inner.DeleteFolder(path);
        }

        public long FileSize(string path)
        {
            return _inner.FileSize(path);
        }

        public DateTime LastWriteTimeUtc(string path)
        {
            return _inner.LastWriteTimeUtc(path);
        }

        public IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames)
        {
            return _inner.FindFiles(folder, extension, skippedFolderNames);
        }

        public IReadOnlyList<string> ListFiles(string folder)
        {
            return _inner.ListFiles(folder);
        }

        public string ResolveRealPath(string path)
        {
            return _inner.ResolveRealPath(path);
        }

        private string FullPathOf(string path)
        {
            return Path.GetFullPath(Path.Combine(_workFolder, path.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    /// <summary>
    /// The real C# analysis, recording the captured files and texts it was asked to judge, and counting every other way it
    /// was asked to read code: a file from disk, a fragment or a folder. Scripted findings, when given, answer a capture.
    /// </summary>
    private sealed class RecordingAnalysis : ICodeAnalysis
    {
        private readonly ICodeAnalysis _inner;
        private readonly List<string> _capturedFiles = new List<string>();
        private readonly List<string> _capturedTexts = new List<string>();

        public RecordingAnalysis(ICodeAnalysis inner)
        {
            _inner = inner;
        }

        public IReadOnlyList<Finding> Scripted { get; set; }

        public IReadOnlyList<string> CapturedFiles
        {
            get { return _capturedFiles; }
        }

        public IReadOnlyList<string> CapturedTexts
        {
            get { return _capturedTexts; }
        }

        public int OtherCalls { get; private set; }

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
            OtherCalls++;

            return _inner.AnalyzeFolder(folder, project, above, rules);
        }

        public IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            OtherCalls++;

            return _inner.AnalyzeFile(file, project, rules);
        }

        public IReadOnlyList<Finding> AnalyzeFile(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            _capturedFiles.Add(Path.GetFullPath(file));
            _capturedTexts.Add(text);

            if(Scripted != null)
                return Scripted;

            return _inner.AnalyzeFile(file, text, project, rules);
        }

        public IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
        {
            OtherCalls++;

            return _inner.AnalyzeFragment(code, project, rules);
        }

        public IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
        {
            OtherCalls++;

            return _inner.JudgeFragment(code, rule);
        }

        public IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule)
        {
            OtherCalls++;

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
    }
}