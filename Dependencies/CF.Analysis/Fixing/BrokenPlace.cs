using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// An artifact that breaks the rule, with what it needs and where it starts.
/// </summary>
internal sealed class BrokenPlace
{
    public BrokenPlace(Artifact artifact, ArtifactNeed need, int start)
    {
        Artifact = artifact;
        Need = need;
        Start = start;
    }

    /// <summary>The artifact.</summary>
    public Artifact Artifact { get; }

    /// <summary>What it needs made true for the rule.</summary>
    public ArtifactNeed Need { get; }

    /// <summary>The position where it starts in the text it was read from.</summary>
    public int Start { get; }
}