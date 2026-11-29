namespace CF.Core.Changes;

/// <summary>How many lines a staged file has.</summary>
/// <param name="Path">The path from the top of the repository.</param>
/// <param name="Lines">The number of lines of the staged copy.</param>
public sealed record StagedFileSize(string Path, int Lines);