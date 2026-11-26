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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartSettingsCommand))]
    [NotifyPropertyChangedFor(nameof(ShowsNoRuleBlock))]
    public partial bool NeedsSetup { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartLabel))]
    [NotifyCanExecuteChangedFor(nameof(StartSettingsCommand))]
    public partial bool IsStarting { get; set; }

    [ObservableProperty]
    public partial string? SetupError { get; set; }

    public string SetupHeading { get { return $"CommitFence is not set up in {_folder.Name}"; } }

    public string SettingsLocation { get { return $"new, at the root of {_folder.Name}"; } }

    public string StartLabel { get { return IsStarting ? "Starting" : "Start CommitFence here"; } }

    public IReadOnlyList<FileLineViewModel> StarterLines { get; } = MakeStarterLines();

    private bool MissingSettings()
    {
        return _setup != null && _folder.InsideRepository && !_setup.HasSettings(_folder.SettingsPath);
    }

    private bool CanStartSettings()
    {
        return NeedsSetup && !IsStarting;
    }

    [RelayCommand(CanExecute = nameof(CanStartSettings))]
    private async Task StartSettingsAsync()
    {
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
