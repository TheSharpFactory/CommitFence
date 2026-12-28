using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// Judges the rules on the artifacts of the files, with the core's own judge.
/// </summary>
/// <remarks>
/// A rule is judged only on the artifacts of its type that have every property its conditions name: an artifact the
/// compiler had no answer for, or one that cannot have the property (a fragment has no file name), is not judged and
/// gives no finding and no exception. The same finding is reported once in a file. The judge keeps nothing of a file, so
/// several files may be judged at the same time.
/// </remarks>
internal sealed class RuleJudge
{
    private static string LanguageId { get; } = "csharp";

    private readonly List<JudgedRule> _rules = new List<JudgedRule>();
    private readonly bool _asksIfNeededAsConstant;

    public RuleJudge(IReadOnlyList<RuleDefinition> rules)
    {
        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Language, LanguageId) != 0)
                continue;

            var judged = new JudgedRule(rule);

            _rules.Add(judged);

            if(AsksIfNeededAsConstant(judged))
                _asksIfNeededAsConstant = true;
        }
    }

    /// <summary>
    /// Whether a file can be judged only after every file of the folder was walked: it has a const field, and a rule asks
    /// whether one is needed as a constant, which another file may tell.
    /// </summary>
    /// <param name="file">The walked file.</param>
    /// <returns>True when the file waits for the others.</returns>
    public bool WaitsForAllFiles(WalkedFile file)
    {
        return _asksIfNeededAsConstant && file.ConstFields.Count > 0;
    }

    /// <summary>
    /// The findings of every rule on one file: the rules in the order they were given, and in each the artifacts in the
    /// order the walker made them.
    /// </summary>
    /// <param name="file">The walked file.</param>
    /// <returns>The findings, each reported once.</returns>
    public IReadOnlyList<Finding> Judge(WalkedFile file)
    {
        var byType = GroupByType(file.Artifacts);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var reported = new List<Finding>();

        foreach(var judged in _rules)
        {
            if(!byType.TryGetValue(judged.Rule.ArtifactType, out var artifacts))
                continue;

            var judgeable = Judgeable(judged, artifacts);

            foreach(var finding in RuleEvaluator.Evaluate(judged.Rule, judgeable))
            {
                if(seen.Add(KeyOf(finding)))
                    reported.Add(finding);
            }
        }

        return reported;
    }

    private static bool AsksIfNeededAsConstant(JudgedRule judged)
    {
        foreach(var name in judged.PropertyNames)
        {
            if(string.CompareOrdinal(name, FieldType.NeededAsConstant) == 0)
                return true;
        }

        return false;
    }

    private static Dictionary<string, List<Artifact>> GroupByType(IReadOnlyList<Artifact> artifacts)
    {
        var byType = new Dictionary<string, List<Artifact>>(StringComparer.Ordinal);

        foreach(var artifact in artifacts)
        {
            if(!byType.TryGetValue(artifact.Type, out var ofType))
            {
                ofType = new List<Artifact>();
                byType[artifact.Type] = ofType;
            }

            ofType.Add(artifact);
        }

        return byType;
    }

    /// <summary>
    /// The artifacts of a rule's type that a rule is judged on: those that have every property its conditions name.
    /// </summary>
    /// <param name="judged">The rule.</param>
    /// <param name="artifacts">The artifacts of the rule's type.</param>
    /// <returns>The artifacts the rule can be judged on, in the order given.</returns>
    public static List<Artifact> Judgeable(JudgedRule judged, List<Artifact> artifacts)
    {
        var judgeable = new List<Artifact>(artifacts.Count);

        foreach(var artifact in artifacts)
        {
            if(HasEveryProperty(artifact, judged.PropertyNames))
                judgeable.Add(artifact);
        }

        return judgeable;
    }

    private static bool HasEveryProperty(Artifact artifact, IReadOnlyList<string> names)
    {
        for(var i = 0; i < names.Count; i++)
        {
            var name = names[i];

            if(artifact.FindProperty(name) == null)
                return false;
        }

        return true;
    }

    private static string KeyOf(Finding finding)
    {
        return string.Concat(
            finding.RuleId,
            "\n",
            finding.Line.Value.ToString(CultureInfo.InvariantCulture),
            "\n",
            finding.Column.Value.ToString(CultureInfo.InvariantCulture),
            "\n",
            finding.Message);
    }
}