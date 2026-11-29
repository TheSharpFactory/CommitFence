namespace CF.App.Rules.Page.Code;

/// <summary>
/// A piece of C# text that has a colour: where it starts, how long it is, and what it is.
/// </summary>
internal readonly record struct CodeToken(int Start, int Length, TokenKind Kind)
{
    public int End
    {
        get
        {
            return Start + Length;
        }
    }
}