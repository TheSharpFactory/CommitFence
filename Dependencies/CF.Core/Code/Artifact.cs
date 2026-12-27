using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// One thing in a source file a rule can be attached to: a method, an if statement, a class and so on. The type is the
/// name of an artifact type of the language's catalog.
/// </summary>
public sealed class Artifact
{
    /// <summary>
    /// The name of the artifact type, such as method.
    /// </summary>
    public string Type { get; init; }

    /// <summary>
    /// The identifier of the language, such as csharp.
    /// </summary>
    public string Language { get; init; }

    /// <summary>
    /// The path of the file, relative to the repository, with forward slashes.
    /// </summary>
    public string File { get; init; }

    /// <summary>
    /// Where the artifact is in the file.
    /// </summary>
    public SourceSpan Span { get; init; }

    /// <summary>
    /// The artifact this one is immediately declared in, if any.
    /// </summary>
    public Artifact Parent { get; init; }

    /// <summary>
    /// Every property of the artifact.
    /// </summary>
    public IReadOnlyList<Property> Properties { get; init; }

    /// <summary>
    /// What the artifact's properties were read from: its own span and, beside it, the spans they depend on. A review
    /// keeps a finding on the artifact when a change touched any of it.
    /// </summary>
    public ArtifactReach Reach { get; init; }

    /// <summary>
    /// The identifier of a build diagnostic this artifact turns into a team rule, so reporting the rule replaces the
    /// plain diagnostic at the same place.
    /// </summary>
    public string CoveredRuleId { get; init; }

    /// <summary>
    /// The message of the build diagnostic named by <see cref="CoveredRuleId" />, so only that diagnostic is replaced
    /// when two diagnostics with one identifier share a place.
    /// </summary>
    public string CoveredMessage { get; init; }

    /// <summary>
    /// The property with this name, or nothing when the artifact has none.
    /// </summary>
    /// <param name="name">The property name to look up.</param>
    /// <returns>The matching property, or <c>null</c> when the artifact does not define <paramref name="name"/>.</returns>
    public Property FindProperty(string name)
    {
        for(var i = 0; i < Properties.Count; i++)
        {
            var property = Properties[i];

            if(string.CompareOrdinal(property.Name, name) == 0)
                return property;
        }

        return null;
    }
}