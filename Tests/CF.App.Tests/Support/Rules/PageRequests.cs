namespace CF.App.Tests.Support.Rules;

/// <summary>
/// Notes whether a row of the Rules screen asked for its page to be opened.
/// </summary>
internal sealed class PageRequests
{
    public bool Requested { get; private set; }

    public void OnOpenPageRequested()
    {
        Requested = true;
    }
}