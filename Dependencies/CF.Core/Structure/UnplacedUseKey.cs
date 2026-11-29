namespace CF.Core.Structure;

/// <summary>
/// Names one use that cannot be judged: the file and member that use a type, and the type and assembly it is declared
/// in. Two uses with the same four values are one use.
/// </summary>
internal readonly record struct UnplacedUseKey
{
    public UnplacedUseKey(string file, string member, string usedType, string usedAssembly)
    {
        File = file;
        Member = member;
        UsedType = usedType;
        UsedAssembly = usedAssembly;
    }

    public string File { get; }

    public string Member { get; }

    public string UsedType { get; }

    public string UsedAssembly { get; }
}