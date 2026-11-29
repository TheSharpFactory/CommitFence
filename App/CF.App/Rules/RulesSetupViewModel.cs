using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CF.App.Parts;
using CF.App.Review;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Services;
using CF.Core.Setup;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules;

/// <summary>
/// The setup of the Rules screen: what it says while the repository has no commitfence.json, the button that writes the first
/// one, what went wrong when it could not, and the next step once it is written. It reads the screen's own model only to read the
/// rules again and to count them.
/// </summary>
internal sealed partial class RulesSetupViewModel : ObservableObject
{
    private static string SettingsName { get; } = "commitfence.json";

    private readonly OpenedFolder _folder;
    private readonly ISetupService _setup;
    private readonly IClock _clock;
    private int _setupVisit;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartSettingsCommand))]
    [NotifyPropertyChangedFor(nameof(ShowsSetup), nameof(ShowsPendingSetupState))]
    public partial bool NeedsSetup { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartLabel), nameof(StartName), nameof(ShowsStartIcon), nameof(SetupState), nameof(ShowsFailedSetupState))]
    [NotifyCanExecuteChangedFor(nameof(StartSettingsCommand))]
    public partial bool IsStarting { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartLabel), nameof(StartName), nameof(ShowsStartIcon), nameof(SetupErrorParts), nameof(SetupState), nameof(ShowsFailedSetupState), nameof(ShowsPendingSetupState))]
    public partial string SetupError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetupConfirmation), nameof(SetupWhen), nameof(ShowsSetup), nameof(SetupState), nameof(SetupHeading), nameof(SetupReservedLine), nameof(SettingsLocation))]
    public partial string SetupWrittenAt { get; private set; }

    [ObservableProperty]
    public partial string SetupErrorDetail { get; private set; }

    [ObservableProperty]
    public partial SetupNextStep CommitSettings { get; private set; }

    public RulesSetupViewModel(RulesViewModel model, RulesParts parts)
    {
        Model = model;
        _folder = parts.Folder;
        _setup = parts.Setup;
        _clock = parts.Clock;
        CopyStarter = CreateCopyStarter();
    }

    /// <summary>
    /// Raised when a start finds that the settings file was made meanwhile and loads it instead of writing one, so the
    /// view can give the keyboard a place: the start button it was on is gone.
    /// </summary>
    public event Action SettingsAppeared;

    /// <summary>
    /// Whether this screen wrote the settings file that is there: the first rule is then asked for here, not in the list.
    /// </summary>
    public bool StartedHere { get; private set; }

    public bool ShowsSetup
    {
        get
        {
            return NeedsSetup || SetupWrittenAt != null;
        }
    }

    public string SetupConfirmation
    {
        get
        {
            if(SetupWrittenAt == null)
                return null;

            return "Started: commitfence.json is written, with no rules yet.";
        }
    }

    public string SetupWhen
    {
        get
        {
            if(SetupWrittenAt == null)
                return null;

            return $" {SetupWrittenAt}.";
        }
    }

    /// <summary>
    /// The Rules screen the setup belongs to: its sample rule and its command that opens the settings file are shown here.
    /// </summary>
    public RulesViewModel Model { get; }

    public string SetupRepository
    {
        get
        {
            return _folder.Name;
        }
    }

    public string SetupState
    {
        get
        {
            if(IsStarting)
                return null;

            if(SetupWrittenAt != null)
                return "Written";

            if(SetupError != null)
                return "Not written";

            return "Not written yet";
        }
    }

    public IReadOnlyList<DoctorTextPart> SetupErrorParts
    {
        get
        {
            if(SetupError == null)
                return null;

            return SetupMessage.WithFileName(SetupError, SettingsName);
        }
    }

    public string SetupHeading
    {
        get
        {
            if(SetupWrittenAt == null)
                return $"CommitFence is not set up in {_folder.Name}";

            return $"CommitFence is set up in {_folder.Name}";
        }
    }

    public string SetupReservedLine
    {
        get
        {
            var place = SetupWrittenAt == null ? "the repository" : _folder.Name;

            return $"The team's rules are kept in commitfence.json at the root of {place}.";
        }
    }

    public string SettingsLocation
    {
        get
        {
            var state = SetupWrittenAt == null ? "new" : "written";

            return $"{state}, at the root of {_folder.Name}";
        }
    }

    public string StartLabel
    {
        get
        {
            if(IsStarting)
                return "Starting";

            if(SetupError != null)
                return "Try again";

            return "Start CommitFence here";
        }
    }

    public string StartName
    {
        get
        {
            if(IsStarting)
                return "Starting, busy";

            return StartLabel;
        }
    }

    public bool ShowsStartIcon
    {
        get
        {
            return !IsStarting && SetupError == null;
        }
    }

    public bool ShowsPendingSetupState
    {
        get
        {
            return NeedsSetup && SetupError == null;
        }
    }

    public bool ShowsFailedSetupState
    {
        get
        {
            return !IsStarting && SetupError != null;
        }
    }

    public IReadOnlyList<FileLineViewModel> StarterLines { get; } = MakeStarterLines();

    public ITextClipboard Clipboard { get; set; }

    public CopyButtonViewModel CopyStarter { get; }

    /// <summary>
    /// Whether the repository is one that has no settings file yet, and so is the one to start.
    /// </summary>
    public bool MissingSettings()
    {
        return _setup != null && _folder.InsideRepository && !_setup.HasSettings(_folder.SettingsPath);
    }

    /// <summary>
    /// Reads again whether the settings file is missing. The note that it was written ends when the file is missing again or
    /// holds a rule.
    /// </summary>
    public void ReadNeed(int ruleCount)
    {
        NeedsSetup = MissingSettings();

        if(NeedsSetup || ruleCount > 0)
            SetupWrittenAt = null;
    }

    /// <summary>
    /// The person left the screen: what a start said stops being shown, and a start still running says nothing when it ends.
    /// </summary>
    public void Left()
    {
        _setupVisit++;
        SetupWrittenAt = null;
    }

    private static string StarterSettingsText()
    {
        return SetupService.StarterSettings;
    }

    private static List<FileLineViewModel> MakeStarterLines()
    {
        var models = new List<FileLineViewModel>();

        foreach(var text in DoctorExcerpt.ReadLines(SetupService.StarterSettings))
        {
            var model = new FileLineViewModel();

            model.Take(new FileLine(models.Count + 1, text), false);
            model.Segments = StarterSegments(text);
            models.Add(model);
        }

        return models;
    }

    private static CodeSegment[] StarterSegments(string text)
    {
        if(text.Contains("\"rules\"", StringComparison.Ordinal))
            return new CodeSegment[] { new CodeSegment("    ", null), new CodeSegment("\"rules\"", "code-string"), new CodeSegment(": []", null) };

        return new CodeSegment[] { new CodeSegment(text, null) };
    }

    private CopyButtonViewModel CreateCopyStarter()
    {
        var parts = new CopyButtonParts
        {
            Label = "Copy",
            Text = StarterSettingsText,
            Clipboard = CurrentClipboard
        };

        return new CopyButtonViewModel(parts);
    }

    private ITextClipboard CurrentClipboard()
    {
        return Clipboard;
    }

    private bool CanStartSettings()
    {
        return NeedsSetup || IsStarting;
    }

    private SetupReport StartSettings()
    {
        return _setup.StartSettings(_folder.FolderPath);
    }

    [RelayCommand(CanExecute = nameof(CanStartSettings), AllowConcurrentExecutions = true)]
    private async Task StartSettingsAsync()
    {
        if(IsStarting || !NeedsSetup)
            return;

        SetupError = null;
        SetupErrorDetail = null;

        if(!MissingSettings())
        {
            Model.Reload();
            RaiseSettingsAppeared();
            return;
        }

        var visit = _setupVisit;

        IsStarting = true;

        try
        {
            var result = await Task.Run(StartSettings);

            if(result.Failed && MissingSettings())
            {
                SetupErrorDetail = RemedyOf(result);
                SetupError = result.Lines[0];
                return;
            }

            StartedHere = result.SettingsCreated;
            Model.Reload();

            if(!result.SettingsCreated && !NeedsSetup)
                RaiseSettingsAppeared();

            if(result.SettingsCreated && !NeedsSetup && Model.TeamRuleCount == 0 && visit == _setupVisit && _clock != null)
                ShowWritten(result);
        }
        finally
        {
            IsStarting = false;
        }
    }

    private static string RemedyOf(SetupReport result)
    {
        if(result.Lines.Count <= 1)
            return null;

        return string.Join(" ", result.Lines.Skip(1));
    }

    private void ShowWritten(SetupReport result)
    {
        var at = _clock.ToLocalTime(_clock.Now).ToString("HH:mm", CultureInfo.InvariantCulture);

        CommitSettings = NextStepOf(result);
        SetupWrittenAt = $"Today, {at}";
    }

    private SetupNextStep NextStepOf(SetupReport result)
    {
        if(result.WorktreeRoot == null)
            return null;

        return new SetupNextStep(new SetupNextStepParts
        {
            WorktreeRoot = result.WorktreeRoot,
            Path = SettingsName,
            Detail = "so the team gets the same rules.",
            Message = "Add CommitFence settings",
            Clipboard = CurrentClipboard
        });
    }

    private void RaiseSettingsAppeared()
    {
        if(SettingsAppeared != null)
            SettingsAppeared();
    }
}