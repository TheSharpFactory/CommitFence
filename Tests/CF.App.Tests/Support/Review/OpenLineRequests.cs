using System.Collections.Generic;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// Every file and line the screen asked the window to open, in the order it asked.
/// </summary>
internal sealed class OpenLineRequests
{
    private readonly List<OpenLineRequest> _requests = new List<OpenLineRequest>();

    public IReadOnlyList<OpenLineRequest> Requests
    {
        get { return _requests; }
    }

    public OpenLineRequest Last
    {
        get { return _requests[_requests.Count - 1]; }
    }

    public void OnOpenLineRequested(string path, int line)
    {
        _requests.Add(new OpenLineRequest(path, line));
    }
}