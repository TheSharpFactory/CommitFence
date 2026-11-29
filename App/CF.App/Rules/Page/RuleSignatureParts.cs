using System.Collections.Generic;

namespace CF.App.Rules.Page;

/// <summary>
/// What the signature of a rule is made of: its title, the kind of code it is about, whether it forbids, its message, why it
/// exists, its paths, and its conditions.
/// </summary>
internal sealed class RuleSignatureParts
{
    public string Title { get; init; }

    public string ArtifactType { get; init; }

    public bool Forbid { get; init; }

    public string Message { get; init; }

    public string Why { get; init; }

    public IReadOnlyList<string> Paths { get; init; }

    public IReadOnlyList<ConditionSignature> Where { get; init; }

    public IReadOnlyList<ConditionSignature> Require { get; init; }
}