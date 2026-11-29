using System;
using System.ComponentModel;
using System.IO;
using CF.App.Architecture;
using CF.App.Dashboard;
using CF.App.Doctor;
using CF.App.Exemptions;
using CF.App.Review;
using CF.App.Rules;
using CF.App.Rules.Page;
using CF.App.Settings;
using CF.App.Updates;
using CF.Composition;
using CF.Core.Ports;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Shell;

/// <summary>
/// The window: which screen the rail shows, which repository the program works on, and the screens themselves.
/// </summary>
internal sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    /// <summary>
    /// The screen the rail has chosen.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RailIndex), nameof(ShowsRules), nameof(ShowsReview), nameof(ShowsDashboard), nameof(ShowsExemptions), nameof(ShowsArchitecture), nameof(ShowsSettings), nameof(ShowsDoctor), nameof(CurrentModel))]
    public partial Screen CurrentScreen { get; set; } = Screen.Rules;

    private readonly IFolderService _folders;

    public MainWindowViewModel(CommitFenceServices services, string folder, string installFolder, ErrorReport errors)
    {
        _folders = services.Folders;
        var opened = _folders.Open(folder);

        Folder = opened;
        VersionText = services.ProductInfo.Name + " " + services.ProductInfo.Version;
        var catalog = new RuleCatalog(services.Rules.ListCatalogs(null, null));

        Rules = new RulesViewModel(new RulesParts
        {
            Rules = services.Rules,
            Folder = opened,
            Catalog = catalog,
            SettingsChanges = new SettingsFileWatcher(opened.SettingsPath),
            EditorConfigChanges = new SettingsFileWatcher(EditorConfigPathOf(opened)),
            Setup = services.Setup,
            Clock = services.Clock,
            Errors = errors
        })
        {
            PathFiles = services.LanguageReports
        };
        Review = new ReviewViewModel(new ReviewParts
        {
            Review = services.Review,
            Clock = services.Clock,
            Folder = opened,
            ShowRule = OpenRule,
            Fixes = services.Fixes,
            Errors = errors
        });
        Updates = new UpdatesViewModel(services.Updater, services.UpdateChecks, services.Clock, opened.FolderPath);
        Dashboard = new DashboardViewModel(services.Stats, opened, OpenDashboardRule, ReviewFromDashboard);
        Exemptions = new ExemptionsViewModel(new ExemptionsParts
        {
            Exemptions = services.Exemptions,
            Rules = services.Rules,
            Folder = opened,
            OpenRule = OpenRule,
            Narrow = NarrowRule
        });
        Architecture = new ArchitectureViewModel(new ArchitectureParts
        {
            Service = services.Structure,
            Clock = services.Clock,
            Folder = opened,
            Changes = new SettingsFileWatcher(opened.SettingsPath),
            HoldsReview = Review.HoldsStructureJudgment,
            OpenReview = OpenStructureJudgment
        });
        Settings = new SettingsViewModel(new SettingsParts
        {
            Services = services,
            Folder = opened,
            Updates = Updates,
            InstallFolder = installFolder
        });
        Doctor = new DoctorViewModel(services.Doctor, services.Clock, opened, services.Setup);
        Updates.WhatsNewRequested += ShowVersionNotes;
        Rules.FileRulesArrived += ShowRulesLine;
        Review.OpenDoctorRequested += ShowDoctor;
        Review.PropertyChanged += OnReviewChanged;
        ShowRulesLine();
    }

    public OpenedFolder Folder { get; private set; }

    /// <summary>
    /// The notice of an error nobody expected, above the update notice.
    /// </summary>
    public ErrorNoticeViewModel ErrorNotice { get; } = new ErrorNoticeViewModel();

    public ReviewViewModel Review { get; }

    public UpdatesViewModel Updates { get; }

    public string VersionText { get; }

    public RulesViewModel Rules { get; }

    public DashboardViewModel Dashboard { get; }

    public ExemptionsViewModel Exemptions { get; }

    public ArchitectureViewModel Architecture { get; }

    public SettingsViewModel Settings { get; }

    public DoctorViewModel Doctor { get; }

    /// <summary>
    /// The place of the screen in the rail's list: the rail is one list of seven items, and a click on it chooses a screen by
    /// name here.
    /// </summary>
    public int RailIndex
    {
        get
        {
            return (int)CurrentScreen;
        }
        set
        {
            if(Enum.IsDefined((Screen)value))
                CurrentScreen = (Screen)value;
        }
    }

    /// <summary>
    /// The screen in view when it is one of the five that answer F5, or null for Rules and Review.
    /// </summary>
    public IScreenModel CurrentModel
    {
        get
        {
            switch(CurrentScreen)
            {
                case Screen.Dashboard:
                    return Dashboard;
                case Screen.Exemptions:
                    return Exemptions;
                case Screen.Architecture:
                    return Architecture;
                case Screen.Settings:
                    return Settings;
                case Screen.Doctor:
                    return Doctor;
                case Screen.Rules:
                case Screen.Review:
                    return null;
                default:
                    throw new ArgumentOutOfRangeException(nameof(CurrentScreen));
            }
        }
    }

    public string RepositoryName
    {
        get
        {
            return Folder.Name;
        }
    }

    public string BranchText
    {
        get
        {
            return Folder.Branch != null ? Folder.Branch : string.Empty;
        }
    }

    public bool HasBranch
    {
        get
        {
            return Folder.Branch != null;
        }
    }

    /// <summary>
    /// What the repository button says in a tooltip and to a screen reader.
    /// </summary>
    public string RepositorySpokenName
    {
        get
        {
            if(Folder.InsideRepository)
                return $"Repository: {Folder.Name}{(Folder.Branch == null ? string.Empty : ", branch " + Folder.Branch)}";

            return $"Folder: {Folder.Name}, not inside a git repository";
        }
    }

    public bool ShowsRules
    {
        get
        {
            return CurrentScreen == Screen.Rules;
        }
    }

    public bool ShowsReview
    {
        get
        {
            return CurrentScreen == Screen.Review;
        }
    }

    public bool ShowsDashboard
    {
        get
        {
            return CurrentScreen == Screen.Dashboard;
        }
    }

    public bool ShowsExemptions
    {
        get
        {
            return CurrentScreen == Screen.Exemptions;
        }
    }

    public bool ShowsArchitecture
    {
        get
        {
            return CurrentScreen == Screen.Architecture;
        }
    }

    public bool ShowsSettings
    {
        get
        {
            return CurrentScreen == Screen.Settings;
        }
    }

    public bool ShowsDoctor
    {
        get
        {
            return CurrentScreen == Screen.Doctor;
        }
    }

    /// <summary>
    /// Reads the repository and its branch again, so the label follows a checkout made outside the app. Called when the window is
    /// activated and when a review starts.
    /// </summary>
    public void RefreshFolder()
    {
        Folder = _folders.Open(Folder.FolderPath);
        OnPropertyChanged(nameof(RepositoryName));
        OnPropertyChanged(nameof(BranchText));
        OnPropertyChanged(nameof(HasBranch));
        OnPropertyChanged(nameof(RepositorySpokenName));
    }

    private void OnReviewChanged(object sender, PropertyChangedEventArgs e)
    {
        if(e.PropertyName == nameof(ReviewViewModel.IsBusy) && Review.IsBusy)
            RefreshFolder();
    }

    partial void OnCurrentScreenChanged(Screen value)
    {
        if(value != Screen.Rules)
            Rules.Left();

        if(value == Screen.Dashboard)
            Dashboard.AgainCommand.Execute(null);

        if(value == Screen.Architecture)
            Architecture.AgainCommand.Execute(null);

        if(value == Screen.Doctor)
            _ = Doctor.ShownAsync();

        if(value == Screen.Settings)
            _ = Settings.ShownAsync();

        if(value == Screen.Exemptions)
        {
            _ = Exemptions.ShownAsync();
        }
        else
        {
            Exemptions.Left();
        }

        if(value != Screen.Review)
            return;

        ShowRulesLine();
        _ = Review.RefreshAsync();
    }

    /// <summary>
    /// Tells the Review screen how many rules are on, as the filter of Rules counts them, once both groups are read.
    /// </summary>
    private void ShowRulesLine()
    {
        Review.ShowRulesLine(Rules.RuleCountsAreKnown ? new RulesOn(Rules.CountOf(RuleFilter.Blocks), Rules.CountOf(RuleFilter.Warns)) : null);
    }

    private void ReviewFromDashboard()
    {
        ShowReview();
        Review.SelectedChoice = Review.Choices[0];
        if(Review.RunCommand.CanExecute(null))
            Review.RunCommand.Execute(null);
    }

    /// <summary>
    /// Shows on the Review screen the result that holds a judgment of the structure, when one of its results does.
    /// </summary>
    private void OpenStructureJudgment(StructureJudgment judgment)
    {
        if(Review.ShowStructureJudgment(judgment))
            ShowReview();
    }

    /// <summary>
    /// The .editorconfig beside the settings file of the folder.
    /// </summary>
    private static string EditorConfigPathOf(OpenedFolder opened)
    {
        var folder = Path.GetDirectoryName(opened.SettingsPath);

        if(folder == null)
            folder = string.Empty;

        return Path.Combine(folder, ".editorconfig");
    }

    private void OpenRule(string ruleId)
    {
        Rules.Reveal(ruleId);
        ShowRules();
    }

    private void OpenDashboardRule(string ruleId)
    {
        if(string.Equals(ruleId, StatsRule.LayerDirectionId, StringComparison.OrdinalIgnoreCase))
        {
            CurrentScreen = Screen.Architecture;
        }
        else if(string.Equals(ruleId, StatsRule.MissingExemptionReasonId, StringComparison.OrdinalIgnoreCase))
        {
            CurrentScreen = Screen.Exemptions;
        }
        else
        {
            OpenRule(ruleId);
        }
    }

    /// <summary>
    /// "Narrow the rule" on Exemptions: the rule opens on Rules with a new condition, and its strip's button comes back here, the
    /// rule still chosen.
    /// </summary>
    private void NarrowRule(string ruleId, string stripText)
    {
        Rules.Narrow(ruleId, new NarrowOrigin(stripText, ShowExemptions));
        ShowRules();
    }

    private void ShowExemptions()
    {
        CurrentScreen = Screen.Exemptions;
    }

    public void ShowRules()
    {
        CurrentScreen = Screen.Rules;
    }

    public void ShowReview()
    {
        CurrentScreen = Screen.Review;
    }

    public void ShowDoctor()
    {
        CurrentScreen = Screen.Doctor;
    }

    /// <summary>
    /// "What's new" in the update notice: Settings opens at the version row with the notes shown.
    /// </summary>
    private void ShowVersionNotes()
    {
        CurrentScreen = Screen.Settings;
        Settings.ShowVersionNotes();
    }

    public void Dispose()
    {
        Architecture.Dispose();
        Rules.Dispose();
    }
}