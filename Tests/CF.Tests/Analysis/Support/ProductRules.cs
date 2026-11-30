using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;
using CF.Tests.Rules.Support;

namespace CF.Tests.Analysis.Support;

/// <summary>
/// The rules of the product's own settings files, as the hook reads them, and the files of the product itself.
/// </summary>
internal static class ProductRules
{
    private static string SharedFile { get; } = "team/commitfence.json";

    private static string OwnFile { get; } = "commitfence.json";

    // The properties that read a file's name or folder (of a file and of a class), and the one that one file cannot answer:
    // a fragment has no file.
    private static string[] FileNames { get; } = { "name", "hasTypeNamedLikeFile" };

    private static string[] ClassNames { get; } = { "isNamedLikeFile", "folder" };

    private static string[] NeededAsConstant { get; } = { "neededAsConstant" };

    private static string[] NotCode { get; } = { "project", "solution", "compiler-warning" };

    /// <summary>The folder of the repository the tests run in: the one that holds CF.slnx.</summary>
    public static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while(folder != null && !File.Exists(Path.Combine(folder.FullName, "CF.slnx")))
        {
            folder = folder.Parent;
        }

        if(folder == null)
            throw new InvalidOperationException("The repository's folder was not found above the tests.");

        return folder.FullName;
    }

    /// <summary>The rules with these ids, from either settings file, in the order of the ids.</summary>
    public static IReadOnlyList<RuleDefinition> Only(params string[] ids)
    {
        var all = Active();
        var found = new List<RuleDefinition>();

        foreach(var id in ids)
        {
            var rule = Find(all, id);

            if(rule == null)
                throw new InvalidOperationException("No active rule has the id " + id);

            found.Add(rule);
        }

        return found;
    }

    /// <summary>Every active rule of the shared file and of the repository's own file.</summary>
    public static IReadOnlyList<RuleDefinition> Active()
    {
        var rules = new List<RuleDefinition>();

        rules.AddRange(RulesFixture.Parse(File.ReadAllText(Path.Combine(RepositoryFolder(), SharedFile))).ActiveRules);
        rules.AddRange(RulesFixture.Parse(File.ReadAllText(Path.Combine(RepositoryFolder(), OwnFile))).ActiveRules);

        return rules;
    }

    /// <summary>
    /// The active rules about C# code that a fragment answers in full: not about a project, a solution or the compiler's
    /// warnings, and none that asks about a file's name or folder or about a const field's need.
    /// </summary>
    public static IReadOnlyList<RuleDefinition> ForFragments()
    {
        var kept = new List<RuleDefinition>();

        foreach(var rule in Active())
        {
            if(IsAboutCode(rule) && !IsLeftUnanswered(rule))
                kept.Add(rule);
        }

        return kept;
    }

    private static RuleDefinition Find(IReadOnlyList<RuleDefinition> rules, string id)
    {
        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Id, id) == 0)
                return rule;
        }

        return null;
    }

    private static bool IsAboutCode(RuleDefinition rule)
    {
        foreach(var type in NotCode)
        {
            if(string.CompareOrdinal(rule.ArtifactType, type) == 0)
                return false;
        }

        return true;
    }

    private static bool IsLeftUnanswered(RuleDefinition rule)
    {
        if(string.CompareOrdinal(rule.ArtifactType, "file") == 0 && AsksAboutAny(rule, FileNames))
            return true;

        if(string.CompareOrdinal(rule.ArtifactType, "class") == 0 && AsksAboutAny(rule, ClassNames))
            return true;

        return AsksAboutAny(rule, NeededAsConstant);
    }

    private static bool AsksAboutAny(RuleDefinition rule, string[] names)
    {
        foreach(var name in names)
        {
            if(Asks(rule.Where, name) || Asks(rule.Require, name))
                return true;
        }

        return false;
    }

    private static bool Asks(IReadOnlyList<RuleCondition> conditions, string name)
    {
        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, name) == 0)
                return true;
        }

        return false;
    }
}