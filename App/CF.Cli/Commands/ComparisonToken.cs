using CF.Core.Rules;

namespace CF.Cli.Commands;

/// <summary>
/// The comparison a condition is written with and how many characters of the text it takes; no width means the text does
/// not start with a comparison.
/// </summary>
internal sealed class ComparisonToken
{
    public ComparisonToken(Comparison comparison, int width)
    {
        Comparison = comparison;
        Width = width;
    }

    public Comparison Comparison { get; }

    public int Width { get; }
}