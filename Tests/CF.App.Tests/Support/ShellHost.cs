using System;
using System.Collections.Generic;
using System.IO;
using CF.App.Shell;
using CF.App.Tests.Support.Review;
using CF.Composition;
using CF.Core.Code;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// The main window's model over a repository folder in a temporary place, with every service a double: the rules are the real
/// rule service over the folder's settings file, the review, the updater and the record of the last check are the test's. The
/// settings file and .editorconfig change for the screens only when the test raises a change, so a late report of the disk about
/// the file the folder was made with never reloads a screen in the middle of a test.
/// </summary>
internal sealed class ShellHost : IDisposable
{
    private readonly TestFolder _folder = new TestFolder();

    public ShellHost()
        : this(new ShellHostParts())
    {
    }

    public ShellHost(ShellHostParts parts)
    {
        var parentFolder = _folder.Path;

        if(parts.ParentFolder != null)
            parentFolder = parts.ParentFolder;

        RepositoryPath = Path.Combine(parentFolder, parts.RepositoryName);
        Directory.CreateDirectory(RepositoryPath);
        if(parts.Settings != null)
            File.WriteAllText(Path.Combine(RepositoryPath, "commitfence.json"), parts.Settings);

        Rules = new RuleServiceDouble(Path.Combine(_folder.Path, "data"));
        if(parts.FileRules != null)
            Rules.FileListings = new List<FileRuleListing> { new FileRuleListing("csharp", ".editorconfig", parts.FileRules, new List<string>()) };

        Review.UseRules(Rules, RepositoryPath);
        Services = new CommitFenceServices
        {
            ProductInfo = new ProductInfoService(),
            Clock = Clock,
            Languages = new List<ILanguage>(),
            Rules = Rules,
            Review = Review,
            Setup = parts.Setup,
            Folders = new FixedFolderService(Samples.Folder(RepositoryPath, name: parts.RepositoryName)),
            Updater = Updater,
            UpdateChecks = Record,
            Doctor = Doctor,
            Settings = SettingsService,
            Structure = Structure,
            LanguageReports = Languages,
            Machine = Machine,
            Exemptions = Exemptions,
            Stats = Stats,
            Fixes = parts.Fixes
        };
        Model = new MainWindowViewModel(new MainWindowParts
        {
            Services = Services,
            Folder = RepositoryPath,
            InstallFolder = Samples.InstallFolder,
            Errors = new ErrorReport(null),
            WatchFile = FileChanges.Watch
        });
    }

    public CommitFenceServices Services { get; }

    public string RepositoryPath { get; }

    public FakeReviewService Review { get; } = new FakeReviewService { PushScope = new FixedPushScope(Samples.PushToOrigin()).Answer };

    public RuleServiceDouble Rules { get; }

    public FixedClock Clock { get; } = new FixedClock(Samples.Now);

    public FakeUpdater Updater { get; } = new FakeUpdater();

    public MemoryCheckRecord Record { get; } = new MemoryCheckRecord();

    public FakeDoctorService Doctor { get; } = new FakeDoctorService();

    public FakeSettingsService SettingsService { get; } = new FakeSettingsService();

    public FakeLanguageService Languages { get; } = new FakeLanguageService();

    public MemoryMachineSettings Machine { get; } = new MemoryMachineSettings();

    public FakeStructureService Structure { get; } = new FakeStructureService();

    public FakeExemptionService Exemptions { get; } = new FakeExemptionService();

    public FakeStatsService Stats { get; } = new FakeStatsService();

    public ManualFileChanges FileChanges { get; } = new ManualFileChanges();

    public MainWindowViewModel Model { get; }

    public void Dispose()
    {
        Model.Dispose();
        _folder.Dispose();
    }
}