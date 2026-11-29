using CF.Core.Changes;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// What a review was asked to look at, as the parts that carry meaning: the remote and the refs of the push.
/// </summary>
internal sealed record ScopeFacts
{
    public ScopeFacts(ScopeKind kind, string remoteName, string remoteUrl, string refs)
    {
        Kind = kind;
        RemoteName = remoteName;
        RemoteUrl = remoteUrl;
        Refs = refs;
    }

    public ScopeKind Kind { get; }

    public string RemoteName { get; }

    public string RemoteUrl { get; }

    public string Refs { get; }
}