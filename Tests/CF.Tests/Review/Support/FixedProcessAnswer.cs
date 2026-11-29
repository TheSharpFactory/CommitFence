using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Returns one fixed process result for any matching request.
/// </summary>
internal sealed class FixedProcessAnswer
{
    private readonly ProcessResult _result;

    public FixedProcessAnswer(ProcessResult result)
    {
        _result = result;
    }

    public ProcessResult Answer(ProcessRequest request)
    {
        return _result;
    }
}