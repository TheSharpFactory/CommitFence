using System.Net;

namespace CF.Tests;

/// <summary>
/// One feed failure test case for <see cref="UpdateReadingTests"/>.
/// </summary>
internal sealed class FeedFailureCase
{
    /// <summary>The reason this failure case is tested.</summary>
    public string Why { get; init; }

    /// <summary>The HTTP status code returned by the local feed.</summary>
    public HttpStatusCode Status { get; init; }

    /// <summary>Whether the feed throws a network error before answering.</summary>
    public bool NoNetwork { get; init; }

    /// <summary>Whether the feed drops the connection while reading the body.</summary>
    public bool Dropped { get; init; }

    /// <summary>The substring expected in the reported problem message, or <c>null</c> when any message suffices.</summary>
    public string Problem { get; init; }
}