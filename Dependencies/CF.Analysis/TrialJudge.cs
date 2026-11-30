using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// Judges one rule on each artifact of its type in a walked file, to tell a person who tries the rule what it says of the
/// code: it breaks it, follows it, or does not cover it, with the reason.
/// </summary>
/// <remarks>
/// An artifact lacking a property a condition names (the compiler had no answer, or the code has no file) is not covered, with
/// the reason said: it gives no exception and is never guessed at. The paths of the rule are not applied.
/// </remarks>
internal static class TrialJudge
{
    private static string LanguageId { get; } = "csharp";

    /// <summary>
    /// The verdict on each artifact of the rule's type, in the order the artifacts start in the code.
    /// </summary>
    /// <param name="file">The walked file.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The verdicts; none for a rule of another language.</returns>
    public static IReadOnlyList<ArtifactVerdict> Judge(WalkedFile file, RuleDefinition rule)
    {
        var verdicts = new List<ArtifactVerdict>();

        if(string.CompareOrdinal(rule.Language, LanguageId) != 0)
            return verdicts;

        var judged = new JudgedRule(rule);

        foreach(var artifact in file.Artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, judged.Rule.ArtifactType) == 0)
                InsertInOrder(verdicts, VerdictOn(judged, artifact));
        }

        return verdicts;
    }

    private static ArtifactVerdict VerdictOn(JudgedRule judged, Artifact artifact)
    {
        var leftOut = RuleTrial.FindLeftOut(judged.Rule, artifact);

        if(leftOut != null)
            return new ArtifactVerdict(TryOutcome.NotCovered, artifact.Span, leftOut);

        var unknown = FirstUnknownProperty(judged, artifact);

        if(unknown != null)
            return new ArtifactVerdict(TryOutcome.NotCovered, artifact.Span, unknown + " is not known, this code alone does not tell it");

        return RuleTrial.JudgeArtifact(judged.Rule, artifact);
    }

    private static string FirstUnknownProperty(JudgedRule judged, Artifact artifact)
    {
        foreach(var name in judged.PropertyNames)
        {
            if(artifact.FindProperty(name) == null)
                return name;
        }

        return null;
    }

    // a stable insertion: the verdicts of artifacts that start at the same place keep the order the walker made them in
    private static void InsertInOrder(List<ArtifactVerdict> verdicts, ArtifactVerdict verdict)
    {
        var index = verdicts.Count;

        while(index > 0 && StartsBefore(verdict, verdicts[index - 1]))
        {
            index--;
        }

        verdicts.Insert(index, verdict);
    }

    private static bool StartsBefore(ArtifactVerdict verdict, ArtifactVerdict other)
    {
        if(verdict.Span.StartLine != other.Span.StartLine)
            return verdict.Span.StartLine < other.Span.StartLine;

        return verdict.Span.StartColumn < other.Span.StartColumn;
    }
}