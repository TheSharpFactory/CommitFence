using System.Collections.Generic;
using CF.App.Review;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.App.Exemptions;

/// <summary>
/// What the screen knows about a rule an exemption names: whether the repository has it as a team rule (a custom rule) or from
/// .editorconfig, its title, its sentence (a team rule) or its line in the file (a rule of the file). A rule the repository does not
/// have is known by its id alone.
/// </summary>
internal sealed class ExemptionRuleInfo
{
    private static readonly List<SentencePieceViewModel> _noSentence = new List<SentencePieceViewModel>();

    private ExemptionRuleInfo()
    {
    }

    public string Id { get; private init; }

    public string Title { get; private init; }

    public ExemptionRuleSource Source { get; private init; }

    /// <summary>
    /// A team rule's sentence in pieces; none for the other kinds.
    /// </summary>
    public IReadOnlyList<SentencePieceViewModel> Sentence { get; private init; }

    /// <summary>
    /// The line of .editorconfig that sets a rule of the file, when it says one.
    /// </summary>
    public int? FileLine { get; private init; }

    public bool IsKnown
    {
        get { return Source != ExemptionRuleSource.Unknown; }
    }

    public bool IsCustom
    {
        get { return Source == ExemptionRuleSource.Custom; }
    }

    public bool IsFromFile
    {
        get { return Source == ExemptionRuleSource.File; }
    }

    public bool HasTitle
    {
        get { return Title.Length > 0; }
    }

    public static ExemptionRuleInfo Unknown(string id)
    {
        return new ExemptionRuleInfo
        {
            Id = id,
            Title = string.Empty,
            Source = ExemptionRuleSource.Unknown,
            Sentence = _noSentence,
            FileLine = null
        };
    }

    public static ExemptionRuleInfo Team(RuleDefinition rule)
    {
        return new ExemptionRuleInfo
        {
            Id = rule.Id,
            Title = rule.Title,
            Source = ExemptionRuleSource.Custom,
            Sentence = SentencePieceViewModel.Of(rule),
            FileLine = null
        };
    }

    public static ExemptionRuleInfo File(FileRule rule)
    {
        return new ExemptionRuleInfo
        {
            Id = rule.Id,
            Title = rule.Title != null ? rule.Title : string.Empty,
            Source = ExemptionRuleSource.File,
            Sentence = _noSentence,
            FileLine = rule.ListedPlace != null ? rule.ListedPlace.Line : (int?)null
        };
    }
}