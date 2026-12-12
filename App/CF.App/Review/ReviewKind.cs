namespace CF.App.Review;

/// <summary>
/// What a review was of: the push, the staged changes, a folder, or the changes on disk that are not staged.
/// </summary>
internal enum ReviewKind
{
    Push,
    Staged,
    Folder,

    /// <summary>
    /// What the working folder changed and is not staged: each changed file as it lies on disk, against the staged copy.
    /// </summary>
    Unstaged
}