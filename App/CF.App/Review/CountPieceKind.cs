namespace CF.App.Review;

/// <summary>
/// The look of a count piece.
/// </summary>
internal enum CountPieceKind
{
    Block,

    Warn,

    Plain,

    Allow,

    /// <summary>
    /// The piece that says one rule is chosen: "Only", its id and a button that shows all again.
    /// </summary>
    Filter,

    /// <summary>
    /// The piece that says how many files the review could not check: the off glyph, then the words at the size of the other counts.
    /// </summary>
    NotChecked
}