using System.Collections.Generic;
using CF.Analysis.Facts;
using CF.Analysis.Reader;
using CF.Core.Code;

namespace CF.Analysis;

/// <summary>
/// What the walker made of one file: its artifacts, and what the const fields of the files need from one another.
/// </summary>
internal sealed class WalkedFile
{
    public WalkedFile(string path, ArtifactWalker walker)
    {
        Path = path;
        Artifacts = walker.Artifacts;
        ConstFields = walker.ConstFields;
        NeededConstKeys = walker.NeededConstKeys;
        ConstChains = walker.ConstChains;
    }

    /// <summary>The full path of the file; null for a fragment of code.</summary>
    public string Path { get; }

    /// <summary>Every artifact of the file, each once, in the order the walker made them.</summary>
    public IReadOnlyList<Artifact> Artifacts { get; }

    /// <summary>The const fields of the file whose answer waits for the other files.</summary>
    public IReadOnlyList<PendingConstField> ConstFields { get; }

    /// <summary>The key of each const field the file names where the language needs a constant.</summary>
    public IReadOnlyCollection<string> NeededConstKeys { get; }

    /// <summary>Each const field the file names in the initializer of another const field.</summary>
    public IReadOnlyList<ConstChain> ConstChains { get; }
}