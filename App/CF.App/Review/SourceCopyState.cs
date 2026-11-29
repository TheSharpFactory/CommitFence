namespace CF.App.Review;

/// <summary>
/// How the copy of a file on disk stands to the text the review read: the same, found again on a line of its own, not found, found
/// more than once, gone, or not compared at all because it could not be read.
/// </summary>
internal enum SourceCopyState
{
    Same,
    Found,
    Lost,
    Ambiguous,
    Gone,
    NotCompared
}