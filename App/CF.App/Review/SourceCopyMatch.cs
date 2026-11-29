namespace CF.App.Review;

internal readonly record struct SourceCopyMatch(SourceCopyMatchKind Kind, int Line = 0);