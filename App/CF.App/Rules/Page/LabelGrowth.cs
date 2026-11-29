using System;
using Avalonia.Media;
using Avalonia.Threading;
using CF.App.Parts;

namespace CF.App.Rules.Page;

/// <summary>
/// The growth of a label of Try it from its left edge, 0 to 1, in 180 ms with the spring: a timer moves the scale until the label is
/// whole, and then takes its transform away.
/// </summary>
internal sealed class LabelGrowth
{
    private static double Milliseconds { get; } = 180;

    private readonly TryLabel _label;
    private readonly ScaleTransform _scale;
    private readonly DateTime _started;
    private readonly DispatcherTimer _timer;

    public LabelGrowth(TryLabel label, ScaleTransform scale, DateTime started)
    {
        _label = label;
        _scale = scale;
        _started = started;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(8) };
        _timer.Tick += OnTick;
    }

    public void Start()
    {
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    private void OnTick(object sender, EventArgs e)
    {
        var progress = (DateTime.UtcNow - _started).TotalMilliseconds / Milliseconds;

        _scale.ScaleX = CubicBezierEasing.Spring.Ease(Math.Min(1, progress));

        if(progress < 1)
            return;

        _timer.Stop();
        _label.RenderTransform = null;
    }
}