using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Adapters.Updates;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;

namespace CF.Composition;

/// <summary>
/// The one place where the parts are put together. Both programs call it once, at start.
/// </summary>
public static class CompositionRoot
{
    /// <summary>
    /// Builds the services with every language and adapter in place.
    /// </summary>
    /// <returns>The services, ready for a program to use.</returns>
    public static CommitFenceServices Create()
    {
        var processRunner = new ProcessRunner();
        var dataFolder = new UserDataFolder();
        var fileSystem = new SystemFileSystem();
        var git = new GitCommandLine(processRunner);
        var productInfo = new ProductInfoService();
        var parts = new CompositionParts
        {
            FileSystem = fileSystem,
            Clock = new SystemClock(),
            ProcessRunner = processRunner,
            DataFolder = dataFolder,
            Git = git,
            ProductInfo = productInfo
        };
        var languages = new List<ILanguage>
        {
            new CSharpLanguage(processRunner, fileSystem, dataFolder)
        };
        var rules = new RuleService(fileSystem, new FileSettingsLock(dataFolder), languages);
        var settingsFile = new SettingsFile(fileSystem, new SettingsReader(languages));
        var judgments = new FileStructureJudgments(dataFolder, fileSystem);
        var history = new FileReviewHistory(dataFolder);
        var review = CreateReviewService(new ReviewServiceRequest
        {
            Parts = parts,
            Languages = languages,
            SettingsFile = settingsFile,
            Judgments = judgments,
            History = history,
            Status = git
        });
        var setup = new SetupService(new SetupServiceParts
        {
            GitSettings = new UserGitSettings(processRunner),
            UserPath = new UserPath(),
            Git = git,
            FileSystem = fileSystem,
            HookGit = git
        });

        var doctor = new DoctorService(new DoctorServiceParts
        {
            Clock = parts.Clock,
            Product = productInfo,
            Git = git,
            Machine = new DoctorMachine(fileSystem, productInfo.Version),
            DataFolder = dataFolder,
            Files = fileSystem,
            Snapshots = new GitSnapshotStore(processRunner, dataFolder),
            Settings = settingsFile,
            Languages = languages
        });

        return new CommitFenceServices
        {
            ProductInfo = parts.ProductInfo,
            Clock = parts.Clock,
            Languages = languages,
            Rules = rules,
            Review = review,
            Setup = setup,
            Folders = new FolderService(fileSystem, git),
            Updater = new ReleaseUpdater(productInfo.Version),
            UpdateChecks = new FileUpdateCheckRecord(dataFolder, UpdateProgramName()),
            Doctor = doctor,
            Settings = new SettingsService(fileSystem, new FileSettingsLock(dataFolder), languages),
            Structure = new StructureService(new StructureServiceParts
            {
                Files = fileSystem,
                SettingsLock = new FileSettingsLock(dataFolder),
                Languages = languages,
                Git = git,
                Judgments = judgments
            }),
            LanguageReports = new LanguageService(git, languages),
            Machine = new FileMachineSettings(dataFolder),
            Exemptions = new ExemptionService(git, languages),
            Stats = new StatsService(git, parts.Clock, history, rules),
            Fixes = new FixService(languages, new GitSnapshotStore(processRunner, dataFolder), new FileReviewLock(dataFolder), fileSystem),
            CleanUp = new CleanUpService(new FilePrivateCopies(dataFolder), new FileCleanUpRecord(dataFolder), parts.Clock, languages)
        };
    }

    /// <summary>
    /// The name of the running program without its extension (commitfence or commitfenceapp), which names its own record
    /// of the last check for a newer release.
    /// </summary>
    private static string UpdateProgramName()
    {
        var name = Path.GetFileNameWithoutExtension(Environment.ProcessPath);

        return string.IsNullOrEmpty(name) ? "commitfence" : name;
    }

    private static ReviewService CreateReviewService(ReviewServiceRequest request)
    {
        var parts = request.Parts;
        var settings = new SettingsInTree(parts.FileSystem, request.SettingsFile, parts.ProductInfo.Version);
        var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
        var fileReviewer = new FileReviewer(parts.FileSystem, request.Languages, analyses);
        var namedFiles = new NamedFilesReview(parts.Clock, request.Languages, settings, fileReviewer);
        var changeSetReview = CreateChangeSetReview(new ChangeSetReviewRequest
        {
            Parts = parts,
            Languages = request.Languages,
            SettingsFile = request.SettingsFile,
            Settings = settings,
            FileReviewer = fileReviewer
        });
        var tree = new TreeReview(new TreeReviewParts
        {
            Clock = parts.Clock,
            Git = parts.Git,
            ReviewLock = new FileReviewLock(parts.DataFolder),
            ProgramLock = new FileProgramLock(),
            ChangeResolver = new ChangeResolver(parts.Git, request.Languages),
            ChangeSetReview = changeSetReview,
            StructureJudgments = request.Judgments,
            History = request.History
        });

        return new ReviewService(namedFiles, tree, new PushScopeFinder(parts.Git), new StagedScopeFinder(parts.Git, request.Status));
    }

    private static ChangeSetReview CreateChangeSetReview(ChangeSetReviewRequest request)
    {
        var parts = request.Parts;
        var snapshots = new GitSnapshotStore(parts.ProcessRunner, parts.DataFolder);
        var reviewLogs = new ReviewLogFolders(parts.DataFolder);
        var toolchain = new ToolchainStage(request.Languages, reviewLogs);
        var structure = new StructureReview(parts.Git, snapshots, reviewLogs, request.SettingsFile);

        return new ChangeSetReview(new ChangeSetReviewParts
        {
            Languages = request.Languages,
            Snapshots = snapshots,
            Settings = request.Settings,
            FileReviewer = request.FileReviewer,
            Toolchains = toolchain,
            StructureReview = structure,
            Git = parts.Git
        });
    }
}