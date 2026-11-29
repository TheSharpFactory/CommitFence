using System.Collections.Generic;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// Every file the screen asked the window to open, in the order it asked.
/// </summary>
internal sealed class FileOpenRequests
{
    private readonly List<FileOpenRequest> _requests = new List<FileOpenRequest>();

    public FileOpenRequest Last
    {
        get { return _requests[_requests.Count - 1]; }
    }

    public void OnOpenFileRequested(string path, int? line)
    {
        _requests.Add(new FileOpenRequest(path, line));
    }
}