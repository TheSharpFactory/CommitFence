using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>
/// Asks the languages for the rules that the repository's own files set, for the repository that holds a settings file.
/// </summary>
internal sealed class FileRules
{
    private readonly IReadOnlyList<ILanguage> _languages;

    public FileRules(IReadOnlyList<ILanguage> languages)
    {
        _languages = languages;
    }

    public IReadOnlyList<FileRuleListing> List(string settingsPath, Strictness strictness = null)
    {
        var repositoryFolder = Path.GetDirectoryName(settingsPath);
        var listings = new List<FileRuleListing>();

        foreach(var language in _languages)
        {
            var source = language.RepositoryRules;

            if(source != null)
                listings.Add(Read(source, repositoryFolder == null ? string.Empty : repositoryFolder, strictness == null ? Strictness.Standard : strictness));
        }

        return listings;
    }

    public FileRule Find(string settingsPath, string ruleId, Strictness strictness = null)
    {
        foreach(var listing in List(settingsPath, strictness))
        {
            foreach(var rule in listing.Rules)
            {
                // Tool rule identifiers can be entered case-insensitively.
                if(string.Equals(rule.Id, ruleId, StringComparison.OrdinalIgnoreCase))
                    return rule;
            }
        }

        return null;
    }

    /// <summary>
    /// The refusal for a change to a rule of a file, or nothing when the id is not such a rule or the file cannot be read
    /// (then the plain answer for an unknown rule stands).
    /// </summary>
    public RuleChangeException RefusalFor(string settingsPath, string ruleId)
    {
        try
        {
            var rule = Find(settingsPath, ruleId);

            if(rule == null)
                return null;

            var location = rule.Line.HasValue ? $", line {rule.Line}" : string.Empty;

            return new RuleChangeException($"{rule.Id} is set in {rule.File}{location}; the product does not change that file.");
        }
        catch(RuleChangeException)
        {
            return null;
        }
    }

    private static FileRuleListing Read(IRepositoryRules source, string repositoryFolder, Strictness strictness)
    {
        try
        {
            var listing = source.Read(repositoryFolder);
            var rules = new List<FileRule>();

            foreach(var rule in listing.Rules)
            {
                rules.Add(WithEffects(rule, strictness));
            }

            return new FileRuleListing(listing.LanguageId, listing.File, rules, listing.Notes);
        }
        catch(RepositoryRulesException exception)
        {
            throw new RuleChangeException(exception.Message);
        }
    }

    private static FileRule WithEffects(FileRule rule, Strictness strictness)
    {
        var main = rule.Main == null ? null : WithEffect(rule.Main, strictness);
        var exceptions = new List<FileRulePlace>();

        foreach(var place in rule.Exceptions)
        {
            exceptions.Add(WithEffect(place, strictness));
        }

        return new FileRule
        {
            Id = rule.Id,
            Title = rule.Title,
            File = rule.File,
            Language = rule.Language,
            Main = main,
            Exceptions = exceptions,
            IsUndescribed = rule.IsUndescribed
        };
    }

    private static FileRulePlace WithEffect(FileRulePlace place, Strictness strictness)
    {
        if(place.State != FileRuleState.On)
            return place;

        var effect = strictness.EffectOf(place.Setting);

        return place with { Severity = effect, State = !effect.HasValue ? FileRuleState.Off : FileRuleState.On };
    }
}