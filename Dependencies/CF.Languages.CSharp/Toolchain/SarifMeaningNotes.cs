using System.Collections.Generic;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The notes of the meaning analyzer in one compiler log, as the texts it wrote: the facts, and the closing entries
/// (there should be exactly one).
/// </summary>
/// <remarks>
/// They are told from the compiler's own diagnostics by their rule identifiers.
/// </remarks>
internal sealed class SarifMeaningNotes
{
    private static string FactRuleId { get; } = "CFM001";
    private static string ClosingRuleId { get; } = "CFM999";

    private SarifMeaningNotes(IReadOnlyList<string> facts, IReadOnlyList<string> closings)
    {
        Facts = facts;
        Closings = closings;
    }

    public IReadOnlyList<string> Facts { get; }

    public IReadOnlyList<string> Closings { get; }

    /// <summary>
    /// Whether this rule identifier is one of the analyzer's: such a result is never a finding.
    /// </summary>
    public static bool IsMeaningRule(string ruleId)
    {
        return string.CompareOrdinal(ruleId, FactRuleId) == 0 || string.CompareOrdinal(ruleId, ClosingRuleId) == 0;
    }

    public static SarifMeaningNotes From(SarifRunDto run)
    {
        var facts = new List<string>();
        var closings = new List<string>();

        if(run.Results != null)
        {
            foreach(var result in run.Results)
            {
                if(string.CompareOrdinal(result.RuleId, FactRuleId) == 0)
                {
                    facts.Add(MessageTextOf(result));
                }
                else if(string.CompareOrdinal(result.RuleId, ClosingRuleId) == 0)
                {
                    closings.Add(MessageTextOf(result));
                }
            }
        }

        return new SarifMeaningNotes(facts, closings);
    }

    private static string MessageTextOf(SarifResultDto result)
    {
        if(result.Message == null || result.Message.Text == null)
            return string.Empty;

        return result.Message.Text;
    }
}