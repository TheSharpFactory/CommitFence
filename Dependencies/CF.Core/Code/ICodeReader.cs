using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// Reads one source file into its artifacts, each with the properties its catalog promises.
/// </summary>
public interface ICodeReader
{
    /// <summary>
    /// The artifacts of the file, in the order they start in the file.
    /// </summary>
    /// <param name="file">The source file to parse.</param>
    /// <returns>The parsed artifacts ordered by starting position.</returns>
    /// <exception cref="CodeReadException">The file does not parse, so its artifacts cannot be trusted.</exception>
    IReadOnlyList<Artifact> Read(CodeFile file);

    /// <summary>
    /// Whether the file holds code switched by a condition on a symbol, of which a reading with no symbols leaves some
    /// out. A file that does not parse has none to speak of.
    /// </summary>
    /// <param name="file">The source file to inspect for conditional compilation branches.</param>
    /// <returns><c>true</c> if conditional directives affect parsed code; otherwise, <c>false</c>.</returns>
    bool HasConditionalSections(CodeFile file);
}