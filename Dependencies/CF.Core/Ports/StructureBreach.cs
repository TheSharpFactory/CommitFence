namespace CF.Core.Ports;

/// <summary>
/// The facts of a use that breaks a layer direction. A record, because two breaches with the same facts are the same
/// breach; it is kept in the file of a repository's last judgment, so its values are set by name and read back by name.
/// </summary>
public sealed record StructureBreach
{
    /// <summary>The module whose code makes the use. Always set.</summary>
    public string FromModule { get; init; }

    /// <summary>The module the use reaches, which the direction forbids. Always set.</summary>
    public string ToModule { get; init; }

    /// <summary>The member whose code makes the use; empty for code outside any member, never null.</summary>
    public string Member { get; init; }

    /// <summary>The type of the other module that is used.</summary>
    public string UsedType { get; init; }

    /// <summary>The path of the file of the use in the repository.</summary>
    public string File { get; init; }

    /// <summary>The line of the use, from 1.</summary>
    public int Line { get; init; }

    /// <summary>Describes the use in the words shared by the screen and the command.</summary>
    public string Sentence
    {
        get
        {
            var user = Member.Length == 0 ? "Code outside any member" : Member;

            return $"{FromModule} may not use {ToModule}. {user} uses {UsedType}, in {File}, line {Line}.";
        }
    }
}