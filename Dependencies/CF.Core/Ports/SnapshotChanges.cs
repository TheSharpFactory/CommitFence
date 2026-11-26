namespace CF.Core.Ports;

/// <summary>The paths and patch that differ from the private copy's index.</summary>
public sealed record SnapshotChanges(IReadOnlyList<string> Files, string Patch);
