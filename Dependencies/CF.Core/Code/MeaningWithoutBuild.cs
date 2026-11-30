using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// What a language knows of the meaning of the files it was handed, with no build: its answers, and the kinds of artifact
/// that no answer without a build can judge.
/// </summary>
public sealed class MeaningWithoutBuild
{
    /// <summary>
    /// What the files mean. Answers with a gap say why the code could not be read, and the rules that need them are not run.
    /// </summary>
    public MeaningAnswers Answers { get; init; }

    /// <summary>
    /// The artifact types whose rules need what only a build reports, such as the compiler's warnings or a project file, or
    /// what no single file can tell. A rule for one of them is left out of the review, which names it as not run.
    /// </summary>
    public IReadOnlyList<string> ArtifactTypesNeedingTheBuild { get; init; }
}