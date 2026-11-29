using CF.App.Parts;

namespace CF.App.Rules;

/// <summary>
/// One place a rule of .editorconfig takes effect in, as the row of the rule writes it: the effect, the words, the pattern, what a
/// screen reader says, and the words after the pattern.
/// </summary>
internal sealed class FileEffectScope
{
    public EffectKind Kind { get; init; }

    public string Text { get; init; }

    public string Pattern { get; init; }

    public string Spoken { get; init; }

    public string Suffix { get; init; } = string.Empty;
}