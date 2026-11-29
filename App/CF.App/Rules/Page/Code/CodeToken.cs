namespace CF.App.Rules.Page.Code;

/// <summary>
/// A piece of C# text that has a colour: where it starts, how long it is, and what it is.
/// </summary>
internal readonly record struct CodeToken
{
    public CodeToken(int start, int length, TokenKind kind)
    {
        Start = start;
        Length = length;
        Kind = kind;
    }

    public int Start { get; }

    public int Length { get; }

    public TokenKind Kind { get; }

    public int End
    {
        get
        {
            return Start + Length;
        }
    }
}