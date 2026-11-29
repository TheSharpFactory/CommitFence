using CF.App.Parts;

namespace CF.App.Rules;

internal sealed record FileEffectScope(EffectKind Kind, string Text, string Pattern, string Spoken, string Suffix = "");