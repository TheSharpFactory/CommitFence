using System;
using System.Collections.Generic;
using CF.Analysis.Facts;
using CF.Analysis.Reader;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Analysis;

/// <summary>
/// What the walker made of one file: its artifacts, and what the const fields of the files need from one another. Once
/// the file is judged, its findings take the place of its artifacts.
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

    private WalkedFile(WalkedFile walked, IReadOnlyList<Finding> findings)
    {
        Path = walked.Path;
        Artifacts = Array.Empty<Artifact>();
        ConstFields = Array.Empty<PendingConstField>();
        NeededConstKeys = walked.NeededConstKeys;
        ConstChains = walked.ConstChains;
        Findings = findings;
    }

    /// <summary>The full path of the file; null for a fragment of code.</summary>
    public string Path { get; }

    /// <summary>Every artifact of the file, each once, in the order the walker made them; empty once the file is judged.</summary>
    public IReadOnlyList<Artifact> Artifacts { get; }

    /// <summary>The const fields of the file whose answer waits for the other files; empty once the file is judged.</summary>
    public IReadOnlyList<PendingConstField> ConstFields { get; }

    /// <summary>The key of each const field the file names where the language needs a constant.</summary>
    public IReadOnlyCollection<string> NeededConstKeys { get; }

    /// <summary>Each const field the file names in the initializer of another const field.</summary>
    public IReadOnlyList<ConstChain> ConstChains { get; }

    /// <summary>What the rules found in the file, empty when they found nothing; null while the file is not judged.</summary>
    public IReadOnlyList<Finding> Findings { get; }

    /// <summary>
    /// The file once judged: its findings and what the const fields of the other files need of it, without its artifacts.
    /// </summary>
    /// <param name="findings">What the rules found in the file.</param>
    /// <returns>The judged file.</returns>
    public WalkedFile Judged(IReadOnlyList<Finding> findings)
    {
        return new WalkedFile(this, findings);
    }
}