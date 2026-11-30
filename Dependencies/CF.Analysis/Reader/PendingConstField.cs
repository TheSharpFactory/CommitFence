using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Reader;

/// <summary>
/// A const field whose answer to "is it needed as a constant" waits until the files that may need it are all read.
/// </summary>
internal sealed class PendingConstField
{
    public PendingConstField(List<Property> properties, IReadOnlyList<string> keys)
    {
        Properties = properties;
        Keys = keys;
    }

    /// <summary>The properties of the field's artifact; the answer is added to this list once it is known.</summary>
    public List<Property> Properties { get; }

    /// <summary>The key of each field the declaration declares.</summary>
    public IReadOnlyList<string> Keys { get; }
}