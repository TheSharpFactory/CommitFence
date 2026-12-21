using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// What the review of a whole folder is given: the files git lists under the folder, the folder of the working tree they
/// are read from, the folder under review inside it, the rules and the run that collects what is found.
/// </summary>
internal sealed class FolderReviewRequest
{
    /// <summary>The files git lists under the folder, each with every line touched.</summary>
    public IReadOnlyList<ChangedFile> Files { get; init; }

    /// <summary>The working folder of the repository, where each file is read.</summary>
    public string TreeFolder { get; init; }

    /// <summary>The folder under review, relative to the repository and with forward slashes; empty for all of it.</summary>
    public string WholeFolder { get; init; }

    /// <summary>The active rules of the settings.</summary>
    public IReadOnlyList<RuleDefinition> Rules { get; init; }

    /// <summary>The run that collects the findings, the coverage and the notes.</summary>
    public ReviewRun Run { get; init; }

    /// <summary>
    /// The folders of the repository the analysis of the folder neither opens nor lists; null when it leaves out none.
    /// </summary>
    public FolderExclusions Exclusions { get; init; }
}