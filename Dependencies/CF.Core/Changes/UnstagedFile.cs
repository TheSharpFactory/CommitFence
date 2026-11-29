namespace CF.Core.Changes;

/// <summary>A file with changes that are not staged.</summary>
/// <param name="Path">The path from the top of the repository.</param>
/// <param name="IsNew">Whether the last commit does not have the file: it is new, not changed.</param>
public sealed record UnstagedFile(string Path, bool IsNew);