using CF.Core.Code;

namespace CF.Core.Rules.Settings;

/// <summary>The catalog property a condition checks and the artifact type that owns it.</summary>
internal sealed class ConditionProperty
{
    public ConditionProperty(PropertyDescriptor descriptor, string artifactTypeName)
    {
        Descriptor = descriptor;
        ArtifactTypeName = artifactTypeName;
    }

    public PropertyDescriptor Descriptor { get; }

    public string ArtifactTypeName { get; }
}