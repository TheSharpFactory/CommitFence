using System;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace CF.App.Settings;

internal sealed class EffectPickerButton : Button
{
    public static readonly StyledProperty<string> EffectValueProperty =
        AvaloniaProperty.Register<EffectPickerButton, string>(nameof(EffectValue), string.Empty);

    public string EffectValue
    {
        get { return GetValue(EffectValueProperty); }
        set { SetValue(EffectValueProperty, value); }
    }

    protected override Type StyleKeyOverride { get { return typeof(Button); } }

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new EffectPickerButtonPeer(this);
    }
}