using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What a review of one change set works with: the languages, the snapshots of trees, the settings, the reader
/// of files, the toolchains, the review of layers and git.
/// </summary>
public sealed class ChangeSetReviewParts
{
    /// <summary>Every language the product can review.</summary>
    public IReadOnlyList<ILanguage> Languages { get; set; }

    /// <summary>Makes and keeps the private copies of the trees under review.</summary>
    public ISnapshotStore Snapshots { get; set; }

    /// <summary>Reads the settings of a tree under review.</summary>
    public SettingsInTree Settings { get; set; }

    /// <summary>Reviews one file against the rules that read its text.</summary>
    public FileReviewer FileReviewer { get; set; }

    /// <summary>Runs the languages' toolchains on the files that changed.</summary>
    public ToolchainStage Toolchains { get; set; }

    /// <summary>Judges the uses between modules against the layer directions.</summary>
    public StructureReview StructureReview { get; set; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; set; }
}