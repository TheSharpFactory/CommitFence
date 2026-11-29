namespace CF.App.Tests.Support.Updates;

/// <summary>
/// What the notice of an update shows in one of its states: the title, the line, the bar and the buttons. The name of the case is
/// the name of the state.
/// </summary>
internal sealed class NoticeStateCase : INamedCase
{
    public string Name { get; init; }

    public string Title { get; init; }

    public string Line { get; init; }

    public string Bar { get; init; }

    public string Buttons { get; init; }
}