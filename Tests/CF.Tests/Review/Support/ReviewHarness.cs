using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.Tests.Review.Support;

/// <summary>
/// The review as the command line runs it, put together from the product's own parts over a repository in memory: the
/// real resolver, settings, readers and rules, and the fakes for git, the private copy, the locks and the build. A test
/// changes the parts it needs before it runs a command.
/// </summary>
internal sealed class ReviewHarness : IDisposable
{
    private readonly TestFolder _folder = new TestFolder();
    private ReviewService _service;

    public ReviewHarness()
    {
        RepositoryFolder = Path.Combine(_folder.Path, "repository");
        Directory.CreateDirectory(RepositoryFolder);
        Fake = new FakeGit(RepositoryFolder);
        Git = Fake;
        Snapshots = new FakeSnapshots(Fake, Path.Combine(_folder.Path, "snapshot"));
        FileSystem = new SystemFileSystem();
        Languages = new List<ILanguage> { new TestLanguage() };
    }

    public string RepositoryFolder { get; }

    /// <summary>
    /// A folder of the test that is not the repository.
    /// </summary>
    public string Scratch
    {
        get { return _folder.Path; }
    }

    public FakeGit Fake { get; }

    public IGit Git { get; set; }

    public ISnapshotStore Snapshots { get; set; }

    public IReviewLock ReviewLock { get; set; } = new NoReviewLock();

    public IFileSystem FileSystem { get; set; }

    public IReadOnlyList<ILanguage> Languages { get; set; }

    /// <summary>
    /// What judges code with no build, one for each language that has it: none by default, as for the test language.
    /// </summary>
    public IReadOnlyList<ICodeAnalysis> Analyses { get; set; } = Array.Empty<ICodeAnalysis>();

    public IStructureJudgments StructureJudgments { get; set; }

    public IReviewHistory History { get; set; }

    public FixedClock Clock { get; } = new FixedClock(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// The review service, put together from the parts as they are now; the same service from then on.
    /// </summary>
    public ReviewService Service()
    {
        if(_service == null)
            _service = CreateService();

        return _service;
    }

    public FakeSnapshots FakeSnapshotStore
    {
        get { return Snapshots as FakeSnapshots; }
    }

    /// <summary>
    /// Runs the command line with the arguments, reading the text as standard input, from the folder (the repository's
    /// own by default).
    /// </summary>
    public CommandOutcome Run(params string[] args)
    {
        return RunWithInput(args, string.Empty);
    }

    public CommandOutcome RunWithInput(string[] args, string input, string currentFolder = null)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var environment = new CommandEnvironment
        {
            CurrentFolder = currentFolder != null ? currentFolder : RepositoryFolder,
            ProgramFolder = "/program",
            ProgramPath = "/program/commitfence",
            Input = new StringReader(input),
            Output = output,
            Error = error,
            ShowTrace = false
        };
        var runner = new CommandRunner(new CommitFenceServices { ProductInfo = new FixedProduct(), Review = Service() }, environment);
        var exitCode = runner.Run(args);

        return new CommandOutcome(exitCode, output.ToString(), error.ToString());
    }

    /// <summary>
    /// Writes the files of a commit the fake git holds into the repository folder, the settings file included: a review
    /// that makes no build reads the working folder, and a commit of the fake git is on no disk until a test puts it there.
    /// A commit a test leaves out of the folder is read from git, as a file the working folder holds in another version is.
    /// </summary>
    /// <param name="commitName">The name the commit was added under.</param>
    public void WriteCommitToWorkFolder(string commitName)
    {
        var files = Fake.FilesOf(FakeGit.TreeIdOf(commitName));

        foreach(var file in files)
        {
            var path = Path.Combine(RepositoryFolder, file.Key);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, file.Value);
        }
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    private ReviewService CreateService()
    {
        var settingsFile = new SettingsFile(FileSystem, new SettingsReader(Languages));
        var settings = new SettingsInTree(FileSystem, settingsFile, FixedProduct.ProgramVersion);
        var fileReviewer = new FileReviewer(FileSystem, Languages, Analyses);
        var logs = new LogFoldersOfTest(Path.Combine(_folder.Path, "logs"));
        var changeSetReview = new ChangeSetReview(new ChangeSetReviewParts
        {
            Languages = Languages,
            Snapshots = Snapshots,
            Settings = settings,
            FileReviewer = fileReviewer,
            Toolchains = new ToolchainStage(Languages, logs),
            StructureReview = new StructureReview(Git, Snapshots, logs, settingsFile),
            Git = Git
        });
        var tree = new TreeReview(new TreeReviewParts
        {
            Clock = Clock,
            Git = Git,
            ReviewLock = ReviewLock,
            ProgramLock = new NoProgramLock(),
            ChangeResolver = new ChangeResolver(Git, Languages),
            ChangeSetReview = changeSetReview,
            StructureJudgments = StructureJudgments,
            History = History
        });

        return new ReviewService(new NamedFilesReview(Clock, Languages, settings, fileReviewer), tree, new PushScopeFinder(Git));
    }
}