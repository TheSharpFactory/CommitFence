namespace CF.Core.Code;

/// <summary>
/// A kind of artifact whose rules no answer without a build can judge, and the reason, in plain words.
/// </summary>
public sealed class ArtifactTypeNeedingTheBuild
{
    /// <summary>
    /// The name of the artifact type, as the catalog gives it.
    /// </summary>
    public string Name { get; init; }

    /// <summary>
    /// Why a rule for this type needs a build, as a phrase that follows "cannot be tried without a build:".
    /// </summary>
    public string Reason { get; init; }
}