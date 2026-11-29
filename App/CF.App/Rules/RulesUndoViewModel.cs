using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules;

/// <summary>
/// The strip that says a rule was removed and offers to bring it back. It stays for ten seconds or until Undo; the screen's own
/// model puts the rule back and opens it.
/// </summary>
internal sealed partial class RulesUndoViewModel : ObservableObject
{
    private static readonly TimeSpan _time = TimeSpan.FromSeconds(10);

    private readonly RulesViewModel _model;
    private readonly DispatcherTimer _timer;
    private RemovedRule _removed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial string Text { get; set; }

    public RulesUndoViewModel(RulesViewModel model)
    {
        _model = model;
        _timer = new DispatcherTimer { Interval = _time };
        _timer.Tick += OnTimeUp;
    }

    /// <summary>
    /// Whether the strip is drawn: a rule was removed and the time to bring it back has not run out.
    /// </summary>
    public bool IsShown
    {
        get
        {
            return Text != null;
        }
    }

    /// <summary>
    /// Offers to bring a rule back, and starts the ten seconds again.
    /// </summary>
    public void Offer(RemovedRule removed)
    {
        _removed = removed;
        Text = $"{removed.Rule.Id} removed.";
        _timer.Stop();
        _timer.Start();
    }

    /// <summary>
    /// Takes the strip away and forgets the rule.
    /// </summary>
    public void Clear()
    {
        _timer.Stop();
        _removed = null;
        Text = null;
    }

    /// <summary>
    /// Stops the ten seconds without taking the strip away.
    /// </summary>
    public void Stop()
    {
        _timer.Stop();
    }

    [RelayCommand]
    private void Undo()
    {
        var removed = _removed;

        if(removed == null)
            return;

        var restored = _model.BringBack(removed);

        Clear();

        if(restored)
            _model.OpenSaved(removed.Rule.Id);
    }

    private void OnTimeUp(object sender, EventArgs e)
    {
        Clear();
    }
}