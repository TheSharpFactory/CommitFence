using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Prompts;

namespace CF.App.Review;

/// <summary>
/// What is known of the rule of a finding: where it comes from, its title, whether it can be opened, its sentence, its prompt,
/// its rule of .editorconfig, and why it exists.
/// </summary>
internal sealed class RuleInfoParts
{
    public FindingSource Source { get; init; }

    public string Title { get; init; }

    public bool CanOpen { get; init; }

    public IReadOnlyList<SentencePieceViewModel> Sentence { get; init; }

    public PromptRule Prompt { get; init; }

    public FileRule FileRule { get; init; }

    public string Why { get; init; }
}