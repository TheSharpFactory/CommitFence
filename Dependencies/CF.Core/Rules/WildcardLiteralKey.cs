namespace CF.Core.Rules;

/// <summary>Identifies a literal character's bit mask in one word of a wildcard segment.</summary>
internal readonly record struct WildcardLiteralKey
{
    public WildcardLiteralKey(int word, char letter)
    {
        Word = word;
        Letter = letter;
    }

    public int Word { get; }

    public char Letter { get; }
}