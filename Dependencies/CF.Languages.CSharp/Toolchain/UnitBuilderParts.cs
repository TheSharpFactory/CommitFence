using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// What a unit builder works with: the file system and dotnet, the folders and files of the review, and the logs kept
/// from earlier compiles.
/// </summary>
internal sealed class UnitBuilderParts
{
    /// <summary>The file system the logs and compiler outputs are read and removed through.</summary>
    public IFileSystem FileSystem { get; init; }

    /// <summary>The dotnet program that builds each unit.</summary>
    public DotnetTool Dotnet { get; init; }

    /// <summary>The folder of the tree under review.</summary>
    public string TreeFolder { get; init; }

    /// <summary>The folder the compiler logs of this review are written to.</summary>
    public string LogFolder { get; init; }

    /// <summary>The targets file that adds the analyzer and the log switches to each build.</summary>
    public string TargetsPath { get; init; }

    /// <summary>The path of the meaning analyzer.</summary>
    public string MeaningPath { get; init; }

    /// <summary>What a kept log must be keyed to before it may stand in for a compile.</summary>
    public EvidenceKey EvidenceKey { get; init; }

    /// <summary>The logs kept from earlier compiles.</summary>
    public KeptEvidence KeptEvidence { get; init; }

    /// <summary>Whether the review covers the whole repository.</summary>
    public bool IsWholeReview { get; init; }
}