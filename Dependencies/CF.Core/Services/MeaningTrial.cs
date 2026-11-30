using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>
/// Gives the artifacts of a sample the meaning a rule needs, read from the sample alone with no build, the way a review
/// without a build does.
/// </summary>
/// <remarks>
/// A rule for a kind of artifact that only a build can judge, and a sample whose meaning could not be read, are answered
/// with the reason, never with a guess. A name the sample uses that it does not declare gives no answer, so a rule does
/// not match there.
/// </remarks>
internal static class MeaningTrial
{
    public static MeaningTrialAnswer Enrich(ILanguage language, RuleDefinition rule, CodeFile file, IReadOnlyList<Artifact> artifacts)
    {
        if(language.Meaning == null)
            return Refused($"the {language.Name} plug-in has no source of meaning");

        var meaning = language.Meaning.CollectWithoutBuild(new List<CodeFile> { file });

        if(meaning == null)
            return Refused($"the {language.Name} plug-in cannot read what code means without a build");

        var buildReason = meaning.FindBuildReason(rule.ArtifactType);

        if(buildReason != null)
            return Refused(buildReason);

        if(!meaning.Answers.IsComplete)
            return Refused("what the code means could not be read: " + meaning.Answers.Gaps[0]);

        return new MeaningTrialAnswer { Artifacts = language.Meaning.Apply(file, artifacts, meaning.Answers) };
    }

    private static MeaningTrialAnswer Refused(string reason)
    {
        return new MeaningTrialAnswer { Reason = reason };
    }
}