using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Applies the rules that need meaning, once the build has answered.
/// </summary>
/// <remarks>
/// When a language has no complete answers, each of its rules that needs meaning and can apply to a reviewed file is
/// reported as not run, which makes the review incomplete: never silently clean.
/// </remarks>
internal static class MeaningRulePass
{
    public static void Run(MeaningRulePassRequest request, ReviewRun run)
    {
        foreach(var language in request.Languages)
        {
            var languageRules = FindRules(request.Rules, language);

            if(languageRules.Count > 0)
                RunLanguage(language, languageRules, request, run);
        }
    }

    public static void ReportNotRun(IReadOnlyList<RuleDefinition> rules, IReadOnlyList<ILanguage> languages, string reason, ReviewRun run)
    {
        foreach(var language in languages)
        {
            foreach(var rule in FindRules(rules, language))
            {
                run.AddNotRun(rule.Id, reason);
            }
        }
    }

    private static List<RuleDefinition> FindRules(IReadOnlyList<RuleDefinition> rules, ILanguage language)
    {
        var found = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Language, language.Id) == 0 && MeaningNeeds.Has(rule, language))
                found.Add(rule);
        }

        return found;
    }

    private static void RunLanguage(ILanguage language, List<RuleDefinition> rules, MeaningRulePassRequest request, ReviewRun run)
    {
        var languageSources = new List<ReadSource>();

        foreach(var candidate in request.Sources)
        {
            if(candidate.Language == language)
                languageSources.Add(candidate);
        }

        if(languageSources.Count == 0)
            return;

        var applicableRules = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(HasApplicableSource(language, rule, languageSources))
                applicableRules.Add(rule);
        }

        if(applicableRules.Count == 0)
            return;

        var found = FindAnswers(request.Answers, language);
        var problem = FindProblem(language, found, request.WithoutBuild);

        if(problem != null)
        {
            ReportNotRun(applicableRules, found, problem, run);
            return;
        }

        foreach(var source in languageSources)
        {
            ApplyRules(applicableRules, source, found, run);
        }
    }

    private static void ReportNotRun(List<RuleDefinition> rules, MeaningAnswers answers, string problem, ReviewRun run)
    {
        var failedBuild = FailedBuildReason.Describe(answers) != null;

        foreach(var rule in rules)
        {
            if(failedBuild)
            {
                run.AddNotRunForFailedBuild(rule.Id, problem);
            }
            else
            {
                run.AddNotRun(rule.Id, problem);
            }
        }
    }

    private static MeaningAnswers FindAnswers(IReadOnlyList<LanguageAnswers> answers, ILanguage language)
    {
        foreach(var candidate in answers)
        {
            if(candidate.Language == language)
                return candidate.Answers;
        }

        return null;
    }

    private static bool HasApplicableSource(ILanguage language, RuleDefinition rule, List<ReadSource> sources)
    {
        foreach(var source in sources)
        {
            if(AppliesToFile(language, rule, source.File.Path))
                return true;
        }

        return false;
    }

    private static bool AppliesToFile(ILanguage language, RuleDefinition rule, string path)
    {
        return language.CanHoldArtifact(path, rule.ArtifactType) && PathFilter.Matches(rule.Paths, path);
    }

    private static string FindProblem(ILanguage language, MeaningAnswers answers, bool withoutBuild)
    {
        if(language.Meaning == null)
            return $"the {language.Name} plug-in has no source of meaning";

        if(answers == null)
            return "the build did not run, so nothing is known about what the code refers to";

        var failedBuild = FailedBuildReason.Describe(answers);

        if(failedBuild != null)
            return failedBuild;

        if(!answers.IsComplete)
            return (withoutBuild ? "what the code means could not be read: " : "the build did not answer completely: ") + answers.Gaps[0];

        return null;
    }

    private static void ApplyRules(List<RuleDefinition> rules, ReadSource source, MeaningAnswers answers, ReviewRun run)
    {
        var language = source.Language;
        var rulesForFile = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(AppliesToFile(language, rule, source.File.Path))
                rulesForFile.Add(rule);
        }

        if(rulesForFile.Count == 0)
            return;

        var missingCoverage = language.Meaning.FindMissingCoverage(source.File, answers);

        if(missingCoverage != null)
        {
            foreach(var rule in rulesForFile)
            {
                run.AddNotRun(rule.Id, missingCoverage);
            }

            return;
        }

        var findings = new List<Finding>();

        foreach(var way in source.Ways)
        {
            var artifacts = language.Meaning.Apply(source.File, way.Artifacts, answers);

            foreach(var rule in rulesForFile)
            {
                findings.AddRange(RuleEvaluator.Evaluate(rule, artifacts));
            }
        }

        var reported = ReportOnce(findings);

        // named files have no change: the whole file is judged
        run.AddFindings(source.Change == null ? reported : ReachFilter.Keep(reported, source.Change));
    }

    /// <summary>
    /// A file compiled in several ways is judged in each, and most of its code is the same in all: a finding is
    /// reported once.
    /// </summary>
    private static List<Finding> ReportOnce(List<Finding> findings)
    {
        var seen = new HashSet<ReadingFindingKey>();
        var reported = new List<Finding>();

        foreach(var finding in findings)
        {
            var key = new ReadingFindingKey(finding.RuleId, finding.Line, finding.Column, finding.Message);

            if(seen.Add(key))
                reported.Add(finding);
        }

        return reported;
    }
}