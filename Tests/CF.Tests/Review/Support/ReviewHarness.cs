using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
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
using CF.Languages.CSharp;

namespace CF.Tests.Review.Support;

/// <summary>
/// The review as the command line runs it, put together from the product's own parts over a repository in memory: the
/// real resolver, settings, readers and rules, and the fakes for git and the program lock. A test changes the parts it
/// needs before it runs a command.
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

    public IFileSystem FileSystem { get; set; }

    public IReadOnlyList<ILanguage> Languages { get; set; }

    /// <summary>
    /// What judges code with no build, one for each language that has it: none by default, as for the test language.
    /// </summary>
    public IReadOnlyList<ICodeAnalysis> Analyses { get; set; } = Array.Empty<ICodeAnalysis>();

    public IReviewHistory History { get; set; }

    public FixedClock Clock { get; } = new FixedClock(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Puts the real C# language and the real analysis of C# in place of the test language: for a test that reviews files
    /// as the product does.
    /// </summary>
    public void UseCSharp()
    {
        Languages = new List<ILanguage> { new CSharpLanguage(new NoProcessRunner(), FileSystem) };
        Analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
    }

    /// <summary>
    /// Makes a commit of the fake git from every file the repository folder holds now.
    /// </summary>
    /// <param name="commitName">The name the commit is added under.</param>
    /// <returns>The id of the commit's tree.</returns>
    public string CommitFolder(string commitName)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var path in Directory.EnumerateFiles(RepositoryFolder, "*", SearchOption.AllDirectories))
        {
            files[Path.GetRelativePath(RepositoryFolder, path).Replace('\\', '/')] = File.ReadAllText(path);
        }

        Fake.AddCommit(commitName, files);

        return FakeGit.TreeIdOf(commitName);
    }

    /// <summary>
    /// Reviews one change set whose files are in the repository folder, the way a review of a change reviews it.
    /// </summary>
    /// <param name="changeSet">The change set to review.</param>
    /// <returns>What the review found and covered.</returns>
    public ReviewResult ReviewChangeSet(ChangeSet changeSet)
    {
        var settingsFile = new SettingsFile(FileSystem, new SettingsReader(Languages));
        var settings = new SettingsInTree(FileSystem, settingsFile, FixedProduct.ProgramVersion);
        var review = new ChangeSetReview(new ChangeSetReviewParts
        {
            Languages = Languages,
            Settings = settings,
            FileReviewer = new FileReviewer(FileSystem, Languages, Analyses),
            Git = Git,
            FileSystem = FileSystem
        });
        var run = new ReviewRun();

        review.Review(Fake.Repository, changeSet, null, run);

        return run.ToResult(TimeSpan.Zero);
    }

    /// <summary>
    /// The review service, put together from the parts as they are now; the same service from then on.
    /// </summary>
    public ReviewService Service()
    {
        if(_service == null)
            _service = CreateService();

        return _service;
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
        var noProcess = new NoProcessRunner();
        var settingsFile = new SettingsFile(FileSystem, new SettingsReader(Languages));
        var settings = new SettingsInTree(FileSystem, settingsFile, FixedProduct.ProgramVersion);
        var fileReviewer = new FileReviewer(FileSystem, Languages, Analyses);
        var parts = new ChangeSetReviewParts
        {
            Languages = Languages,
            Settings = settings,
            FileReviewer = fileReviewer,
            Git = Git,
            FileSystem = FileSystem
        };
        var tree = new TreeReview(new TreeReviewParts
        {
            Clock = Clock,
            Git = Git,
            ProgramLock = new NoProgramLock(),
            ChangeResolver = new ChangeResolver(Git, Languages, FileSystem),
            ChangeSetReview = new ChangeSetReview(parts),
            History = History,
            UnstagedReview = new UnstagedFileReview(new UnstagedGitChanges(noProcess), parts)
        });

        return new ReviewService(new NamedFilesReview(Clock, settings, fileReviewer, FileSystem), tree, new PushScopeFinder(Git), new StagedScopeFinder(Git, new GitCommandLine(noProcess)));
    }
}