using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>The files to review in one tree and the settings that apply to them.</summary>
internal sealed class ChangeSetFiles
{
    public ChangeSetFiles(TreeUnderReview tree, IReadOnlyList<ChangedFile> files, RuleSettings settings)
    {
        Tree = tree;
        Files = files;
        Settings = settings;
    }

    public TreeUnderReview Tree { get; }

    public IReadOnlyList<ChangedFile> Files { get; }

    public RuleSettings Settings { get; }

    /// <summary>The folders the review of a whole folder leaves out; null when it leaves out none.</summary>
    public FolderExclusions Exclusions { get; init; }
}