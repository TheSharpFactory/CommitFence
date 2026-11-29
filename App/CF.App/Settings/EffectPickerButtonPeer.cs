using System;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;

namespace CF.App.Settings;

internal sealed class EffectPickerButtonPeer : ButtonAutomationPeer, IValueProvider
{
    private readonly EffectPickerButton _owner;

    public EffectPickerButtonPeer(EffectPickerButton owner)
        : base(owner)
    {
        _owner = owner;
    }

    public bool IsReadOnly
    {
        get { return true; }
    }

    public string Value
    {
        get { return _owner.EffectValue; }
    }

    public void SetValue(string value)
    {
        throw new InvalidOperationException("Choose an effect from the picker.");
    }
}