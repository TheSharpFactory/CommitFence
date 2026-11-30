using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Judges the rules that need meaning in a review that makes no build: each language reads what its changed files mean
/// from the text of the files, and the rules it can judge that way are applied.
/// </summary>
/// <remarks>
/// A rule whose kind of artifact the language says only a build can judge is left out, and the note of a review without a
/// build names it. A language that cannot answer without a build keeps the rules that need meaning out too.
/// </remarks>
internal static class QuickMeaningPass
{
    public static void Run(QuickMeaningRequest request, ReviewRun run)
    {
        var answers = new List<LanguageAnswers>();
        var languages = new List<ILanguage>();
        var rules = new List<RuleDefinition>();

        foreach(var language in request.Languages)
        {
            var meaning = AskLanguage(language, request.Sources);

            if(meaning == null)
                continue;

            answers.Add(new LanguageAnswers(language, meaning.Answers));
            languages.Add(language);
            rules.AddRange(RulesTheLanguageCanJudge(request.Rules, language, meaning));
        }

        if(languages.Count == 0)
            return;

        MeaningRulePass.Run(new MeaningRulePassRequest { Rules = rules, Sources = request.Sources, Answers = answers, Languages = languages, WithoutBuild = true }, run);
    }

    private static MeaningWithoutBuild AskLanguage(ILanguage language, IReadOnlyList<ReadSource> sources)
    {
        if(language.Meaning == null)
            return null;

        var files = new List<CodeFile>();

        foreach(var source in sources)
        {
            if(source.Language == language)
                files.Add(source.File);
        }

        if(files.Count == 0)
            return null;

        return language.Meaning.CollectWithoutBuild(files);
    }

    private static List<RuleDefinition> RulesTheLanguageCanJudge(IReadOnlyList<RuleDefinition> rules, ILanguage language, MeaningWithoutBuild meaning)
    {
        var judged = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Language, language.Id) == 0 && !NeedsTheBuild(rule, meaning))
                judged.Add(rule);
        }

        return judged;
    }

    private static bool NeedsTheBuild(RuleDefinition rule, MeaningWithoutBuild meaning)
    {
        foreach(var artifactType in meaning.ArtifactTypesNeedingTheBuild)
        {
            if(string.CompareOrdinal(artifactType, rule.ArtifactType) == 0)
                return true;
        }

        return false;
    }
}