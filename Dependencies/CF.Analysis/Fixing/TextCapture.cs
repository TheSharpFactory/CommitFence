namespace CF.Analysis.Fixing;

/// <summary>
/// What the compiler tells of a called method and the text of an expression passed to it.
/// </summary>
internal enum TextCapture
{
    /// <summary>The method does not receive the text of the expression.</summary>
    NotKept,

    /// <summary>A parameter of the method marked CallerArgumentExpression receives the text of the expression.</summary>
    Kept,

    /// <summary>The call does not resolve, so whether the method receives the text is not known.</summary>
    NotKnown
}