using System.Globalization;
using CF.App.Parts;
using CF.App.Review;
using CF.Core.Code;
using CF.Core.Services;
using CF.Core.Setup;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules;

internal sealed partial class RulesViewModel
{
    private readonly ISetupService? _setup;
    private readonly GroupNoteViewModel _setupNote;
    private bool _startedHere;
    private int _setupVisit;
    private const string _settingsName = "commitfence.json";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartSettingsCommand))]
    [NotifyPropertyChangedFor(nameof(ShowsNoRuleBlock))]
    public partial bool NeedsSetup { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartLabel), nameof(StartName), nameof(ShowsStartIcon))]
    [NotifyCanExecuteChangedFor(nameof(StartSettingsCommand))]
    public partial bool IsStarting { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartLabel), nameof(StartName), nameof(ShowsStartIcon), nameof(SetupErrorParts), nameof(ShowsListSetupError))]
    public partial string? SetupError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetupConfirmationParts), nameof(ShowsListConfirmation))]
    public partial string? SetupConfirmation { get; private set; }

    public bool ShowsListConfirmation { get { return IsOnePane && SetupConfirmation != null; } }

    public bool ShowsListSetupError { get { return IsOnePane && SetupError != null; } }

    public IReadOnlyList<DoctorTextPart>? SetupConfirmationParts
    {
        get { return SetupConfirmation == null ? null : SetupMessage.WithFileName(SetupConfirmation, _settingsName); }
    }

    public IReadOnlyList<DoctorTextPart>? SetupErrorParts
    {
        get { return SetupError == null ? null : SetupMessage.WithFileName(SetupError, _settingsName); }
    }

    public string SetupHeading { get { return $"CommitFence is not set up in {_folder.Name}"; } }

    public string SettingsLocation { get { return $"new, at the root of {_folder.Name}"; } }

    public string StartLabel { get { return IsStarting ? "Starting" : SetupError != null ? "Try again" : "Start CommitFence here"; } }

    public string StartName { get { return IsStarting ? "Starting, busy" : StartLabel; } }

    public bool ShowsStartIcon { get { return !IsStarting && SetupError == null; } }

    public IReadOnlyList<FileLineViewModel> StarterLines { get; } = MakeStarterLines();

    private bool MissingSettings()
    {
        return _setup != null && _folder.InsideRepository && !_setup.HasSettings(_folder.SettingsPath);
    }

    private bool CanStartSettings()
    {
        return NeedsSetup || IsStarting;
    }

    public void Left()
    {
        _setupVisit++;
        SetupConfirmation = null;
    }

    [RelayCommand(CanExecute = nameof(CanStartSettings), AllowConcurrentExecutions = true)]
    private async Task StartSettingsAsync()
    {
        if(IsStarting || !NeedsSetup)
            return;

        var visit = _setupVisit;
        IsStarting = true;
        SetupError = null;
        try
        {
            var result = await Task.Run(() => _setup!.StartSettings(_folder.FolderPath));
            if(result.Failed)
            {
                SetupError = result.Lines[0];
                return;
            }

            _startedHere = true;
            Reload();
            if(result.SettingsCreated && !NeedsSetup && _definitions.Count == 0 && visit == _setupVisit && _clock != null)
            {
                var at = _clock.ToLocalTime(_clock.Now).ToString("HH:mm", CultureInfo.InvariantCulture);
                SetupConfirmation = $"Wrote {_settingsName} at the root of {_folder.Name}, {at}.";
            }
        }
        finally
        {
            IsStarting = false;
        }
    }

    private static List<FileLineViewModel> MakeStarterLines()
    {
        var models = new List<FileLineViewModel>();
        foreach(var text in DoctorExcerpt.ReadLines(SetupService.StarterSettings))
        {
            var model = new FileLineViewModel();
            model.Take(new FileLine(models.Count + 1, text), false);
            model.Segments = text.Contains("\"rules\"", StringComparison.Ordinal)
                ? [new CodeSegment("    ", null), new CodeSegment("\"rules\"", "code-string"), new CodeSegment(": []", null)]
                : [new CodeSegment(text, null)];
            models.Add(model);
        }

        return models;
    }
}
