using System.Threading.Tasks;
using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>
/// The preview of the fix of one finding, made when the finding first asks for it and shared with the findings of the same file
/// and rule in the same review.
/// </summary>
internal sealed class FixPreparation
{
    private readonly ReviewFixSession _session;
    private readonly ReviewFixQueue _queue;
    private readonly FixRequest _request;

    public FixPreparation(ReviewFixSession session, ReviewFixQueue queue, FixRequest request)
    {
        _session = session;
        _queue = queue;
        _request = request;
    }

    public Task<FixAnswer> PrepareAsync()
    {
        return _session.PrepareAsync(_queue, _request, WasFileFixed);
    }

    private bool WasFileFixed()
    {
        return _session.WasFileFixed(_request.Finding.File);
    }
}