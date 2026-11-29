using System;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;

namespace CF.App.Settings;

internal sealed class EffectPickerButtonPeer(EffectPickerButton owner) : ButtonAutomationPeer(owner), IValueProvider
{
    public bool IsReadOnly { get { return true; } }
    public string Value { get { return owner.EffectValue; } }

    public void SetValue(string value)
    {
        throw new InvalidOperationException("Choose an effect from the picker.");
    }
}