using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// The writers of properties and the plain forms of constructs that a fix can use.
/// </summary>
internal sealed class WriterCatalog
{
    private readonly IReadOnlyList<IPropertyWriter> _writers;
    private readonly IReadOnlyList<IPlainForm> _plainForms;

    public WriterCatalog(IReadOnlyList<IPropertyWriter> writers, IReadOnlyList<IPlainForm> plainForms)
    {
        _writers = writers;
        _plainForms = plainForms;
    }

    /// <summary>The writer of the property of an artifact type, or nothing when there is none.</summary>
    public IPropertyWriter FindWriter(string artifactType, string property)
    {
        foreach(var writer in _writers)
        {
            if(string.CompareOrdinal(writer.ArtifactType, artifactType) == 0 && string.CompareOrdinal(writer.Property, property) == 0)
                return writer;
        }

        return null;
    }

    /// <summary>The plain form of a kind of construct, or nothing when there is none.</summary>
    public IPlainForm FindPlainForm(string kind)
    {
        foreach(var plainForm in _plainForms)
        {
            if(string.CompareOrdinal(plainForm.Kind, kind) == 0)
                return plainForm;
        }

        return null;
    }
}