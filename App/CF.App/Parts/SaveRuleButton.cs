using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace CF.App.Parts;

/// <summary>Save stays keyboard reachable so pressing it can focus the part that blocks saving.</summary>
internal sealed class SaveRuleButton : Button
{
    public static readonly StyledProperty<bool> UnavailableProperty = AvaloniaProperty.Register<SaveRuleButton, bool>(nameof(Unavailable));

    public bool Unavailable
    {
        get { return GetValue(UnavailableProperty); }
        set { SetValue(UnavailableProperty, value); }
    }

    protected override Type StyleKeyOverride { get { return typeof(Button); } }

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new SaveRuleButtonPeer(this);
    }

    private sealed class SaveRuleButtonPeer(SaveRuleButton owner) : ButtonAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()
        {
            return base.IsEnabledCore() && !owner.Unavailable;
        }
    }
}
