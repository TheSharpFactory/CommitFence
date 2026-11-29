using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Prompts;

/// <summary>
/// What the prompt says about the rule behind a finding: its title and, for a team rule, its sentence. A rule of the
/// repository's own file has a title at most, and no sentence.
/// </summary>
public sealed class PromptRule
{
    /// <summary>
    /// Creates what is known of a rule.
    /// </summary>
    /// <param name="title">The rule's title, or empty text when none is defined.</param>
    /// <param name="sentence">The team rule expressed as one sentence, or <c>null</c> for a file rule.</param>
    public PromptRule(string title, string sentence)
    {
        Title = title;
        Sentence = sentence;
    }

    /// <summary>
    /// The title, or an empty text when the rule has none.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// The rule as one sentence, or nothing when the rule has none.
    /// </summary>
    public string Sentence { get; }

    /// <summary>
    /// A team rule: its title and its sentence.
    /// </summary>
    /// <param name="rule">The team rule definition to format for the prompt.</param>
    /// <returns>A prompt rule containing the definition's title and generated sentence.</returns>
    public static PromptRule Of(RuleDefinition rule)
    {
        return new PromptRule(rule.Title, RuleSentence.Of(rule));
    }

    /// <summary>
    /// A rule of the repository's own file: its title, when it has one.
    /// </summary>
    /// <param name="rule">The repository file rule to format for the prompt.</param>
    /// <returns>A prompt rule containing the file rule's title (or empty text) and no sentence.</returns>
    public static PromptRule Of(FileRule rule)
    {
        var title = rule.Title == null ? string.Empty : rule.Title;

        return new PromptRule(title, null);
    }
}