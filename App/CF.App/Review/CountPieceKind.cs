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
    Filter
}