using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using CF.App.Updates;
using CF.Core.Ports;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Settings;

/// <summary>
/// The update status row of Settings: what the updates say now, in the words of the notice for the states they share and in its own
/// words for the checks the person asked for. The row shows an update whether or not the notice was sent away with Later, and the
/// answer of a check that was asked for is shown here only.
/// </summary>
internal sealed partial class UpdateStatusViewModel : ObservableObject
{
    private readonly IUpdateCheckRecord _record;
    private readonly IClock _clock;

    public UpdateStatusViewModel(UpdatesViewModel updates, IUpdateCheckRecord record, IClock clock)
    {
        Updates = updates;
        _record = record;
        _clock = clock;
        Updates.PropertyChanged += OnUpdatesPropertyChanged;
    }

    public UpdatesViewModel Updates { get; }

    public UpdateStatusKind Kind
    {
        get
        {
            var running = RunningKind();

            if(running.HasValue)
                return running.Value;

            if(Updates.IsChecking)
                return UpdateStatusKind.Checking;

            if(Updates.HasUpdate)
                return Updates.ProblemText != null ? UpdateStatusKind.CannotUpdate : UpdateStatusKind.Available;

            if(Updates.CheckProblem != null)
                return UpdateStatusKind.CouldNotCheck;

            if(Updates.HasAnswered)
                return UpdateStatusKind.UpToDate;

            return !_record.LastCheckUtc.HasValue ? UpdateStatusKind.NeverChecked : UpdateStatusKind.LastChecked;
        }
    }

    /// <summary>
    /// The first words of the row, in weight 600; empty when the state has none.
    /// </summary>
    public string Lead
    {
        get
        {
            var version = Updates.AvailableRelease != null ? Updates.AvailableRelease.Version : null;

            switch(Kind)
            {
                case UpdateStatusKind.Available:
                case UpdateStatusKind.CannotUpdate:
                    return $"{version} is available.";
                case UpdateStatusKind.Downloading:
                case UpdateStatusKind.SizeNotKnown:
                    return $"Downloading {version}";
                case UpdateStatusKind.Replacing:
                    return $"Replacing the files with {version}";
                case UpdateStatusKind.Installed:
                case UpdateStatusKind.InstalledCouldNotRestart:
                    return $"{version} is installed.";
                case UpdateStatusKind.Cancelled:
                    return "The update was cancelled.";
                case UpdateStatusKind.Failed:
                    return "The update failed.";
                case UpdateStatusKind.UpToDate:
                case UpdateStatusKind.NeverChecked:
                case UpdateStatusKind.LastChecked:
                case UpdateStatusKind.Checking:
                case UpdateStatusKind.CouldNotCheck:
                case UpdateStatusKind.Cancelling:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind));
            }
        }
    }

    /// <summary>
    /// The rest of the line, in weight 400.
    /// </summary>
    public string Rest
    {
        get
        {
            switch(Kind)
            {
                case UpdateStatusKind.UpToDate:
                    return $"Up to date. Checked {WhenText}.";
                case UpdateStatusKind.LastChecked:
                    return $"Last checked {WhenText}.";
                case UpdateStatusKind.NeverChecked:
                    return "Not checked yet.";
                case UpdateStatusKind.Checking:
                    return "Checking for updates";
                case UpdateStatusKind.CouldNotCheck:
                    return "Could not check for updates.";
                case UpdateStatusKind.Available:
                case UpdateStatusKind.CannotUpdate:
                    return $"You have {Updates.CurrentVersion}.";
                case UpdateStatusKind.Cancelling:
                    return "Cancelling the update";
                case UpdateStatusKind.Replacing:
                    return "Too late to cancel.";
                case UpdateStatusKind.Installed:
                    return "Restarting.";
                case UpdateStatusKind.InstalledCouldNotRestart:
                    return "Close the app and start it again to use it.";
                case UpdateStatusKind.Cancelled:
                    return $"You still have {Updates.CurrentVersion}.";
                case UpdateStatusKind.Failed:
                    return Updates.Failure;
                case UpdateStatusKind.Downloading:
                case UpdateStatusKind.SizeNotKnown:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind));
            }
        }
    }

    /// <summary>
    /// The line under the first, in the quiet type: the reason of a check that failed (also while an update is known), why this copy
    /// cannot update itself, or what is left after a failure.
    /// </summary>
    public string Meta
    {
        get
        {
            switch(Kind)
            {
                case UpdateStatusKind.CouldNotCheck:
                    return EmptyIfNull(Updates.CheckProblem);
                case UpdateStatusKind.CannotUpdate:
                    return CannotUpdateMeta();
                case UpdateStatusKind.Available:
                    return EmptyIfNull(FailedCheckText);
                case UpdateStatusKind.Failed:
                    return $"You still have {Updates.CurrentVersion}. Try again, or download it from the release page.";
                case UpdateStatusKind.UpToDate:
                case UpdateStatusKind.NeverChecked:
                case UpdateStatusKind.LastChecked:
                case UpdateStatusKind.Checking:
                case UpdateStatusKind.Downloading:
                case UpdateStatusKind.SizeNotKnown:
                case UpdateStatusKind.Cancelling:
                case UpdateStatusKind.Replacing:
                case UpdateStatusKind.Installed:
                case UpdateStatusKind.InstalledCouldNotRestart:
                case UpdateStatusKind.Cancelled:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind));
            }
        }
    }

    /// <summary>
    /// The rest of the line as it follows the first words: a space between them when there are first words.
    /// </summary>
    public string RestText
    {
        get { return HasLead ? " " + Rest : Rest; }
    }

    public bool HasLead
    {
        get { return Lead.Length > 0; }
    }

    public bool HasMeta
    {
        get { return Meta.Length > 0; }
    }

    /// <summary>
    /// The row reads as one text for a screen reader, which hears it whenever it changes.
    /// </summary>
    public string SpokenText
    {
        get
        {
            var candidates = new string[] { Lead, Rest, PercentText, Meta };
            var parts = new List<string>(candidates.Length);

            foreach(var part in candidates)
            {
                if(part.Length > 0)
                    parts.Add(part);
            }

            return string.Join(' ', parts);
        }
    }

    public UpdateStatusMark Mark
    {
        get
        {
            switch(Kind)
            {
                case UpdateStatusKind.UpToDate:
                case UpdateStatusKind.Installed:
                case UpdateStatusKind.InstalledCouldNotRestart:
                    return UpdateStatusMark.Tick;
                case UpdateStatusKind.Checking:
                case UpdateStatusKind.Cancelling:
                case UpdateStatusKind.Replacing:
                    return UpdateStatusMark.Ring;
                case UpdateStatusKind.Failed:
                    return UpdateStatusMark.Failure;
                case UpdateStatusKind.Available:
                case UpdateStatusKind.CannotUpdate:
                    return UpdateStatusMark.Download;
                case UpdateStatusKind.NeverChecked:
                case UpdateStatusKind.LastChecked:
                case UpdateStatusKind.CouldNotCheck:
                case UpdateStatusKind.Downloading:
                case UpdateStatusKind.SizeNotKnown:
                case UpdateStatusKind.Cancelled:
                    return UpdateStatusMark.None;
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind));
            }
        }
    }

    public bool ShowsMark
    {
        get { return Mark != UpdateStatusMark.None; }
    }

    public bool ShowsTick
    {
        get { return Mark == UpdateStatusMark.Tick; }
    }

    public bool ShowsDownloadMark
    {
        get { return Mark == UpdateStatusMark.Download; }
    }

    public bool ShowsRing
    {
        get { return Mark == UpdateStatusMark.Ring; }
    }

    public bool ShowsFailureBadge
    {
        get { return Mark == UpdateStatusMark.Failure; }
    }

    public bool ShowsBar
    {
        get
        {
            var kind = Kind;

            return kind == UpdateStatusKind.Downloading || kind == UpdateStatusKind.SizeNotKnown;
        }
    }

    public bool ShowsPercent
    {
        get { return Kind == UpdateStatusKind.Downloading; }
    }

    public string PercentText
    {
        get { return ShowsPercent ? Updates.PercentText : string.Empty; }
    }

    public double BarFraction
    {
        get { return Updates.BarFraction; }
    }

    /// <summary>
    /// The row is taller and its items stand at the top: a state with a second line.
    /// </summary>
    public bool IsTall
    {
        get { return HasMeta; }
    }

    /// <summary>
    /// The buttons stand on a line of their own, at the right: a failure has two and a reason that is long.
    /// </summary>
    public bool ButtonsOnOwnLine
    {
        get { return Kind == UpdateStatusKind.Failed; }
    }

    /// <summary>
    /// Where the buttons stand in the row: at its right end, or on a line of their own under the words.
    /// </summary>
    public int ButtonsRow
    {
        get { return ButtonsOnOwnLine ? 2 : 0; }
    }

    public int ButtonsColumn
    {
        get { return ButtonsOnOwnLine ? 0 : 2; }
    }

    public int ButtonsColumnSpan
    {
        get { return ButtonsOnOwnLine ? 3 : 1; }
    }

    /// <summary>
    /// The buttons of the state, in the order the row draws them.
    /// </summary>
    public IReadOnlyList<UpdateStatusButton> Buttons
    {
        get
        {
            var page = Updates.AvailableRelease != null && Updates.AvailableRelease.PageUri != null;

            switch(Kind)
            {
                case UpdateStatusKind.UpToDate:
                case UpdateStatusKind.NeverChecked:
                case UpdateStatusKind.LastChecked:
                case UpdateStatusKind.Cancelled:
                    return new UpdateStatusButton[] { UpdateStatusButton.CheckNow };
                case UpdateStatusKind.CouldNotCheck:
                    return new UpdateStatusButton[] { UpdateStatusButton.TryCheckAgain };
                case UpdateStatusKind.Available:
                    return new UpdateStatusButton[] { UpdateStatusButton.UpdateNow };
                case UpdateStatusKind.CannotUpdate:
                    return page ? new UpdateStatusButton[] { UpdateStatusButton.OpenReleasePage } : Array.Empty<UpdateStatusButton>();
                case UpdateStatusKind.Downloading:
                case UpdateStatusKind.SizeNotKnown:
                    return new UpdateStatusButton[] { UpdateStatusButton.Cancel };
                case UpdateStatusKind.Failed:
                    return page ? new UpdateStatusButton[] { UpdateStatusButton.OpenReleasePage, UpdateStatusButton.TryUpdateAgain } : new UpdateStatusButton[] { UpdateStatusButton.TryUpdateAgain };
                case UpdateStatusKind.Checking:
                case UpdateStatusKind.Cancelling:
                case UpdateStatusKind.Replacing:
                case UpdateStatusKind.Installed:
                case UpdateStatusKind.InstalledCouldNotRestart:
                    return Array.Empty<UpdateStatusButton>();
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind));
            }
        }
    }

    public bool ShowsCheckNow
    {
        get { return HasButton(UpdateStatusButton.CheckNow); }
    }

    public bool ShowsTryCheckAgain
    {
        get { return HasButton(UpdateStatusButton.TryCheckAgain); }
    }

    public bool ShowsUpdateNow
    {
        get { return HasButton(UpdateStatusButton.UpdateNow); }
    }

    public bool ShowsCancel
    {
        get { return HasButton(UpdateStatusButton.Cancel); }
    }

    public bool ShowsReleasePage
    {
        get { return HasButton(UpdateStatusButton.OpenReleasePage); }
    }

    public bool ShowsTryUpdateAgain
    {
        get { return HasButton(UpdateStatusButton.TryUpdateAgain); }
    }

    /// <summary>
    /// In one pane the status leads the page while an update waits, runs or failed: every state but "Up to date", "Last checked",
    /// "Not checked yet" and the checks.
    /// </summary>
    public bool LeadsOnePane
    {
        get
        {
            var kind = Kind;

            return kind != UpdateStatusKind.UpToDate
                && kind != UpdateStatusKind.NeverChecked
                && kind != UpdateStatusKind.LastChecked
                && kind != UpdateStatusKind.Checking;
        }
    }

    /// <summary>
    /// "Check now" and F5: asks for the latest release. The end of a cancelled update is closed first, since the answer of a check
    /// replaces it.
    /// </summary>
    [RelayCommand]
    private async Task CheckNowAsync()
    {
        if(Kind == UpdateStatusKind.Cancelled)
            Updates.DismissCommand.Execute(null);

        await Updates.CheckAsync(true);
    }

    private void OnUpdatesPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(string.Empty);
    }

    private bool HasButton(UpdateStatusButton button)
    {
        var buttons = Buttons;

        for(var i = 0; i < buttons.Count; i++)
        {
            if(buttons[i] == button)
                return true;
        }

        return false;
    }

    private string CannotUpdateMeta()
    {
        var parts = new List<string>(2);

        if(!string.IsNullOrEmpty(Updates.ProblemText))
            parts.Add(Updates.ProblemText);

        var failedCheck = FailedCheckText;

        if(!string.IsNullOrEmpty(failedCheck))
            parts.Add(failedCheck);

        return string.Join('\n', parts);
    }

    private static string EmptyIfNull(string text)
    {
        if(text == null)
            return string.Empty;

        return text;
    }

    private UpdateStatusKind? RunningKind()
    {
        switch(Updates.NoticeState)
        {
            case UpdateNoticeState.Downloading:
                return UpdateStatusKind.Downloading;
            case UpdateNoticeState.SizeNotKnown:
                return UpdateStatusKind.SizeNotKnown;
            case UpdateNoticeState.Cancelling:
                return UpdateStatusKind.Cancelling;
            case UpdateNoticeState.Replacing:
                return UpdateStatusKind.Replacing;
            case UpdateNoticeState.Installed:
                return UpdateStatusKind.Installed;
            case UpdateNoticeState.InstalledCouldNotRestart:
                return UpdateStatusKind.InstalledCouldNotRestart;
            case UpdateNoticeState.Cancelled:
                return UpdateStatusKind.Cancelled;
            case UpdateNoticeState.Failed:
                return UpdateStatusKind.Failed;
            case UpdateNoticeState.None:
            case UpdateNoticeState.Available:
            case UpdateNoticeState.CannotUpdate:
                return null;
            default:
                throw new ArgumentOutOfRangeException(nameof(UpdatesViewModel.NoticeState));
        }
    }

    /// <summary>
    /// "today, 09:14" or "21 Nov, 16:10", in the local time of the last check that worked.
    /// </summary>
    private string WhenText
    {
        get
        {
            var last = _record.LastCheckUtc;

            if(!last.HasValue)
                return string.Empty;

            var at = DateTime.SpecifyKind(last.Value, DateTimeKind.Utc).ToLocalTime();
            var day = at.Date == _clock.Now.ToLocalTime().Date ? "today" : at.ToString("d MMM", CultureInfo.InvariantCulture);

            return $"{day}, {at.ToString("HH:mm", CultureInfo.InvariantCulture)}";
        }
    }

    /// <summary>
    /// The check that was asked for and failed, said under the words of an update that is known; null when no such check failed.
    /// </summary>
    private string FailedCheckText
    {
        get { return Updates.CheckProblem == null ? null : $"Could not check for updates. {Updates.CheckProblem}".TrimEnd(); }
    }
}