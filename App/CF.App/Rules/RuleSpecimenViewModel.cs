using System.Collections.Generic;
using CF.App.Review;

namespace CF.App.Rules;

/// <summary>
/// The picture of a rule that the block with no rule shows: the sample first rule, written the way a finding writes a rule.
/// </summary>
internal sealed class RuleSpecimenViewModel
{
    /// <summary>
    /// The pieces of the sample rule's sentence.
    /// </summary>
    public IReadOnlyList<SentencePieceViewModel> Pieces { get; } = SentencePieceViewModel.Specimen();

    /// <summary>
    /// What a screen reader says for the specimen.
    /// </summary>
    public string SpokenName { get; } = "For example: for if statement, where statements in body is 1 and body fits on one line is true, require braces is false";
}