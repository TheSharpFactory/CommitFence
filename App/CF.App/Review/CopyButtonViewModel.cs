using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// A button that puts a prompt on the clipboard: its label and its icon say "Copied" for 1600 ms after a click, then both
/// return.
/// </summary>
internal sealed partial class CopyButtonViewModel : ObservableObject
{
    private static readonly TimeSpan _copiedTime = TimeSpan.FromMilliseconds(1600);

    private readonly Func<string> _text;
    private readonly Func<ITextClipboard> _clipboard;
    private string IdleSpokenName { get; }
    private DispatcherTimer _timer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsCopied { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyCommand))]
    public partial bool IsAvailable { get; set; } = true;

    public CopyButtonViewModel(CopyButtonParts parts)
    {
        Label = parts.Label;
        IdleSpokenName = parts.SpokenName == null ? parts.Label : parts.SpokenName;
        IsPrimary = parts.IsPrimary;
        _text = parts.Text;
        _clipboard = parts.Clipboard;
    }

    /// <summary>
    /// What the button says at rest.
    /// </summary>
    public string Label { get; }

    public bool IsPrimary { get; }

    public string SpokenName
    {
        get
        {
            return IsCopied ? "Copied" : IdleSpokenName;
        }
    }

    /// <summary>
    /// Brings back the label and the icon; the timer calls it when the time of "Copied" is up.
    /// </summary>
    public void EndCopied()
    {
        if(_timer != null)
            _timer.Stop();

        IsCopied = false;
    }

    [RelayCommand(CanExecute = nameof(IsAvailable))]
    private async Task CopyAsync()
    {
        if(!IsAvailable)
            return;

        var clipboard = _clipboard();

        if(clipboard == null)
            return;

        await clipboard.SetTextAsync(_text());
        IsCopied = true;
        StartTimer();
    }

    private void OnCopiedTime(object sender, EventArgs args)
    {
        EndCopied();
    }

    private void StartTimer()
    {
        if(_timer == null)
        {
            _timer = new DispatcherTimer { Interval = _copiedTime };
            _timer.Tick += OnCopiedTime;
        }

        _timer.Stop();
        _timer.Start();
    }
}