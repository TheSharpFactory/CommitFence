using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// The lines of the plain report for the rules that were not run: the rules that share a reason are one line.
/// </summary>
internal static class NotRunLines
{
    /// <summary>
    /// One line for each reason a rule was not run, written where the first rule with that reason was reported, and one
    /// line for each other sentence of what was left out.
    /// </summary>
    /// <param name="result">The result of the review.</param>
    /// <returns>The lines, each starting with "not run: ".</returns>
    public static List<string> Of(ReviewResult result)
    {
        var groups = GroupRules(result);
        var written = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<string>();

        foreach(var sentence in result.Skipped)
        {
            var group = FindGroupOf(groups, sentence);

            if(group == null)
            {
                lines.Add("not run: " + sentence);
            }
            else if(written.Add(group.Reason))
            {
                lines.Add(group.Describe());
            }
        }

        return lines;
    }

    private static List<RulesWithOneReason> GroupRules(ReviewResult result)
    {
        var groups = new List<RulesWithOneReason>();

        foreach(var entry in result.Coverage)
        {
            if(entry.Kind != CoverageKind.Rule || entry.Status != CoverageStatus.Skipped)
                continue;

            var id = entry.What.AsSpan(Coverage.RuleNamePrefix.Length).ToString();
            var group = FindGroupFor(groups, entry.Reason);

            if(group == null)
            {
                groups.Add(new RulesWithOneReason(entry.Reason, id));
            }
            else
            {
                group.Add(id);
            }
        }

        return groups;
    }

    private static RulesWithOneReason FindGroupFor(List<RulesWithOneReason> groups, string reason)
    {
        foreach(var group in groups)
        {
            if(string.CompareOrdinal(group.Reason, reason) == 0)
                return group;
        }

        return null;
    }

    private static RulesWithOneReason FindGroupOf(List<RulesWithOneReason> groups, string sentence)
    {
        foreach(var group in groups)
        {
            if(group.Says(sentence))
                return group;
        }

        return null;
    }

    private sealed class RulesWithOneReason
    {
        private readonly List<string> _ids = new List<string>();

        public RulesWithOneReason(string reason, string firstId)
        {
            Reason = reason;
            _ids.Add(firstId);
        }

        public string Reason { get; }

        public void Add(string id)
        {
            if(!_ids.Contains(id))
                _ids.Add(id);
        }

        public bool Says(string sentence)
        {
            foreach(var id in _ids)
            {
                if(string.CompareOrdinal(sentence, $"{id} was not run: {Reason}") == 0)
                    return true;
            }

            return false;
        }

        public string Describe()
        {
            if(_ids.Count == 1)
                return $"not run: {_ids[0]} was not run: {Reason}";

            return $"not run: {_ids.Count} rules were not run ({string.Join(", ", _ids)}): {Reason}";
        }
    }
}