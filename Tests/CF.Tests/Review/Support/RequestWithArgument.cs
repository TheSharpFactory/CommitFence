using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Matches a process request that contains a given command-line argument.
/// </summary>
internal sealed class RequestWithArgument
{
    private readonly string _argument;

    public RequestWithArgument(string argument)
    {
        _argument = argument;
    }

    public bool Matches(ProcessRequest request)
    {
        foreach(var candidate in request.Arguments)
        {
            if(string.CompareOrdinal(candidate, _argument) == 0)
                return true;
        }

        return false;
    }
}