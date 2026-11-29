using CommunityToolkit.Mvvm.Input;

namespace CF.App.Exemptions;

internal sealed record ExemptionRowAction
{
    public ExemptionRowAction(string text, IRelayCommand command, bool opensLine = false, bool opensRule = false)
    {
        Text = text;
        Command = command;
        OpensLine = opensLine;
        OpensRule = opensRule;
    }

    public string Text { get; }

    public IRelayCommand Command { get; }

    public bool OpensLine { get; }

    public bool OpensRule { get; }

    public bool IsQuiet
    {
        get { return !OpensLine && !OpensRule; }
    }
}