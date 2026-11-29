namespace CF.App.Review;

/// <summary>
/// What a review was of: the push, the staged changes or a folder.
/// </summary>
internal enum ReviewKind
{
    Push,
    Staged,
    Folder
}