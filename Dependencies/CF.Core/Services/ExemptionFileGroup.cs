using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>The exemptions of one file.</summary>
public sealed record ExemptionFileGroup
{
    /// <summary>Creates a exemption file group.</summary>
    /// <param name="path">The path of the file relative to the repository.</param>
    /// <param name="exemptions">The exemptions in that file, in source order.</param>
    public ExemptionFileGroup(string path, IReadOnlyList<ExemptionEntry> exemptions)
    {
        Path = path;
        Exemptions = exemptions;
    }

    /// <summary>The path of the file relative to the repository.</summary>
    public string Path { get; init; }

    /// <summary>The exemptions in that file, in source order.</summary>
    public IReadOnlyList<ExemptionEntry> Exemptions { get; init; }
}