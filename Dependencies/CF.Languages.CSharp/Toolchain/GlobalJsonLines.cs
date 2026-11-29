namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The 1-based line numbers of the version and rollForward properties in a repository's global.json.
/// </summary>
internal sealed class GlobalJsonLines
{
    public GlobalJsonLines(int? version, int? rollForward)
    {
        Version = version;
        RollForward = rollForward;
    }

    public static GlobalJsonLines Empty { get; } = new GlobalJsonLines(null, null);

    public int? Version { get; }

    public int? RollForward { get; }
}