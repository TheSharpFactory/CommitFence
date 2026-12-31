using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Reader;

/// <summary>
/// A const field whose answer to "is it needed as a constant" waits until the files that may need it are all read.
/// </summary>
internal sealed class PendingConstField
{
    public PendingConstField(List<Property> properties, IReadOnlyList<string> keys, bool mayBeNeededUnseen)
    {
        Properties = properties;
        Keys = keys;
        MayBeNeededUnseen = mayBeNeededUnseen;
    }

    /// <summary>The properties of the field's artifact; the answer is added to this list once it is known.</summary>
    public List<Property> Properties { get; }

    /// <summary>The key of each field the declaration declares.</summary>
    public IReadOnlyList<string> Keys { get; }

    /// <summary>
    /// Whether code that is not read may need the field: finding no need for it is then no answer. Always false when every
    /// file of the folder is read.
    /// </summary>
    public bool MayBeNeededUnseen { get; }
}