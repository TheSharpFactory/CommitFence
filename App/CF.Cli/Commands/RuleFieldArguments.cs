using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Cli.Commands;

/// <summary>
/// The parts of a rule that rules add and rules set take as options, as typed. It only carries them; the service judges
/// them.
/// </summary>
internal sealed class RuleFieldArguments
{
    public string Language { get; set; }

    public string ArtifactType { get; set; }

    public Severity? Severity { get; set; }

    public string Title { get; set; }

    public List<ConditionDraft> Where { get; set; }

    public List<ConditionDraft> Require { get; set; }

    public bool Forbid { get; set; }

    public List<string> Paths { get; set; }

    public string Message { get; set; }

    public string Why { get; set; }

    public bool NoWhere { get; set; }

    public bool NoPaths { get; set; }

    public bool NoMessage { get; set; }

    public bool NoWhy { get; set; }

    public bool IsEmpty
    {
        get { return Language == null && ArtifactType == null && !Severity.HasValue && Title == null && Where == null && Require == null && !Forbid && Paths == null && Message == null && Why == null && !NoWhere && !NoPaths && !NoMessage && !NoWhy; }
    }

    public RuleDraft ToDraft(string ruleId)
    {
        return new RuleDraft
        {
            Id = ruleId,
            Language = Language,
            ArtifactType = TextOrEmpty(ArtifactType),
            Severity = Severity.HasValue ? Severity.Value : Core.Findings.Severity.Block,
            Title = TextOrEmpty(Title),
            Where = ConditionsOrNone(Where),
            Require = ConditionsOrNone(Require),
            Forbid = Forbid,
            Paths = Paths == null ? new List<string>() : Paths,
            Message = Message,
            Why = Why
        };
    }

    private static string TextOrEmpty(string text)
    {
        if(text == null)
            return string.Empty;

        return text;
    }

    private static List<ConditionDraft> ConditionsOrNone(List<ConditionDraft> conditions)
    {
        if(conditions == null)
            return new List<ConditionDraft>();

        return conditions;
    }

    public RuleChange ToChange()
    {
        return new RuleChange
        {
            Title = Title,
            ArtifactType = ArtifactType,
            Where = NoWhere ? new List<ConditionDraft>() : Where,
            Require = Require,
            Forbid = Forbid ? true : null,
            Paths = NoPaths ? new List<string>() : Paths,
            Message = NoMessage ? string.Empty : Message,
            Why = NoWhy ? string.Empty : Why
        };
    }
}