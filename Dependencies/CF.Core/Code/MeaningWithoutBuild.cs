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
    /// what no single file can tell, each with the reason. A rule for one of them is left out of the review, which names it
    /// as not run, and cannot be tried on sample code.
    /// </summary>
    public IReadOnlyList<ArtifactTypeNeedingTheBuild> ArtifactTypesNeedingTheBuild { get; init; }

    /// <summary>
    /// Why a rule for this kind of artifact needs a build, or nothing when an answer without a build can judge it.
    /// </summary>
    /// <param name="artifactType">The name of the artifact type of the rule.</param>
    /// <returns>The reason, or <c>null</c> when the rule can be judged without a build.</returns>
    public string FindBuildReason(string artifactType)
    {
        foreach(var type in ArtifactTypesNeedingTheBuild)
        {
            if(string.CompareOrdinal(type.Name, artifactType) == 0)
                return type.Reason;
        }

        return null;
    }
}