namespace CF.Core.Changes;

/// <summary>
/// One line git gives a pre-push hook: the local ref and object being pushed, and the remote ref and the object the
/// remote has there.
/// </summary>
public sealed class PushedRef
{
    private static char ZeroDigit { get; } = '0';

    /// <summary>
    /// Creates a pushed ref.
    /// </summary>
    /// <param name="localRef">The local ref, or (delete) when the remote ref is being deleted.</param>
    /// <param name="localObject">The object being pushed, all zeros for a deletion.</param>
    /// <param name="remoteRef">The ref on the remote.</param>
    /// <param name="remoteObject">The object the remote has at that ref, all zeros when the ref is new.</param>
    public PushedRef(string localRef, string localObject, string remoteRef, string remoteObject)
    {
        LocalRef = localRef;
        LocalObject = localObject;
        RemoteRef = remoteRef;
        RemoteObject = remoteObject;
    }

    /// <summary>
    /// The local ref, or (delete) when the remote ref is being deleted.
    /// </summary>
    public string LocalRef { get; }

    /// <summary>
    /// The object being pushed, all zeros for a deletion.
    /// </summary>
    public string LocalObject { get; }

    /// <summary>
    /// The ref on the remote.
    /// </summary>
    public string RemoteRef { get; }

    /// <summary>
    /// The object the remote has at that ref, all zeros when the ref is new.
    /// </summary>
    public string RemoteObject { get; }

    /// <summary>
    /// Whether the push deletes the remote ref.
    /// </summary>
    public bool IsDeletion
    {
        get { return IsZero(LocalObject); }
    }

    /// <summary>
    /// Whether the remote does not have the ref yet.
    /// </summary>
    public bool IsNewOnRemote
    {
        get { return IsZero(RemoteObject); }
    }

    private static bool IsZero(string objectId)
    {
        foreach(var digit in objectId)
        {
            if(digit != ZeroDigit)
                return false;
        }

        return true;
    }
}