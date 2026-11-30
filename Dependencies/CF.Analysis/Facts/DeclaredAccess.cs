namespace CF.Analysis.Facts;

/// <summary>
/// The access a declaration really has, as the compiler says, and the access of the type it is declared in, written as
/// the words rules use.
/// </summary>
internal sealed class DeclaredAccess
{
    public DeclaredAccess(string access, string containerAccess)
    {
        Access = access;
        ContainerAccess = containerAccess;
    }

    /// <summary>The declared access of the declaration; every part of a partial type taken together.</summary>
    public string Access { get; }

    /// <summary>The declared access of the type the declaration is in, or none for a type.</summary>
    public string ContainerAccess { get; }
}