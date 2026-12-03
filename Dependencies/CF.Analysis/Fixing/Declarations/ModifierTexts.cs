using System;
using System.Collections.Generic;
using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The modifiers of a declaration as the reader of the code reads them: every modifier keyword, in the order written, one
/// space between them. Taken from the tokens of the head, either the ones the code has or the ones the model writes.
/// </summary>
internal static class ModifierTexts
{
    private static string OpenBracket { get; } = "[";

    private static string CloseBracket { get; } = "]";

    /// <summary>The modifier text of the declaration as the writer of the model writes it.</summary>
    /// <param name="type">The type of the declaration.</param>
    /// <param name="model">The declaration, as an object of the model.</param>
    public static string Of(DeclarationType type, DeclarationBase model)
    {
        return Join(WordsOf(HeadTokens.OfModel(type, model)));
    }

    /// <summary>The modifier keywords of a head: the run of keywords that follows its attributes.</summary>
    /// <param name="tokens">The tokens of the head.</param>
    public static List<string> WordsOf(IReadOnlyList<HeadToken> tokens)
    {
        var words = new List<string>();
        var index = AfterAttributes(tokens);

        while(index < tokens.Count && ModifierKeywords.IsModifier(tokens[index].Text))
        {
            words.Add(tokens[index].Text);
            index++;
        }

        return words;
    }

    /// <summary>The modifier keywords of a text, in the order they stand.</summary>
    /// <param name="text">A modifier text.</param>
    public static List<string> WordsOf(string text)
    {
        var words = new List<string>();
        var rest = text.AsSpan();

        while(rest.Length > 0)
        {
            var space = rest.IndexOf(' ');

            if(space < 0)
            {
                words.Add(rest.ToString());

                break;
            }

            if(space > 0)
                words.Add(rest.Slice(0, space).ToString());

            rest = rest.Slice(space + 1);
        }

        return words;
    }

    /// <summary>The words joined by one space.</summary>
    /// <param name="words">The modifier keywords.</param>
    public static string Join(IReadOnlyList<string> words)
    {
        return string.Join(" ", words);
    }

    // The attribute lists come first, each from its opening bracket to the bracket that closes it.
    private static int AfterAttributes(IReadOnlyList<HeadToken> tokens)
    {
        var index = 0;
        var depth = 0;

        while(index < tokens.Count)
        {
            var text = tokens[index].Text;

            if(depth == 0 && string.CompareOrdinal(text, OpenBracket) != 0)
                return index;

            if(string.CompareOrdinal(text, OpenBracket) == 0)
                depth++;

            if(string.CompareOrdinal(text, CloseBracket) == 0)
                depth--;

            index++;
        }

        return index;
    }
}