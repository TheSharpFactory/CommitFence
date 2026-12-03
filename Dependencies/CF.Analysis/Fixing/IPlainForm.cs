namespace CF.Analysis.Fixing;

/// <summary>
/// Writes a kind of construct as its plain form: the code without the construct.
/// </summary>
internal interface IPlainForm
{
    /// <summary>The kind of construct this is the plain form of.</summary>
    string Kind { get; }

    /// <summary>Writes the place without the construct.</summary>
    /// <param name="place">The place of the construct.</param>
    WriteResult WriteWithout(Place place);
}