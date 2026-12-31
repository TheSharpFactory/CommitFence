using System;

namespace CF.Analysis.Style;

/// <summary>
/// How a naming rule wants a name to be spelled.
/// </summary>
internal sealed class NamingConvention
{
    private const int _pascalCase = 1;
    private const int _camelCase = 2;
    private const int _firstWordUpper = 3;
    private const int _allUpper = 4;

    private static int AllLower { get; } = 5;

    private readonly string _prefix;
    private readonly string _suffix;
    private readonly string _separator;
    private readonly int _capitalization;

    private NamingConvention(string prefix, string suffix, string separator, int capitalization)
    {
        _prefix = prefix;
        _suffix = suffix;
        _separator = separator;
        _capitalization = capitalization;
    }

    /// <summary>
    /// What a name has to look like, for a message: "Pascal case, prefix 'I'".
    /// </summary>
    public string Description
    {
        get
        {
            return CapitalizationName() + Part("prefix", _prefix) + Part("suffix", _suffix) + Part("word separator", _separator);
        }
    }

    /// <summary>
    /// Reads a convention from the values of its four settings.
    /// </summary>
    /// <param name="prefix">What a name starts with, or null for a missing setting.</param>
    /// <param name="suffix">What a name ends with, or null.</param>
    /// <param name="separator">What parts the words of a name, or null: a name is then one word.</param>
    /// <param name="capitalization">One of the five names an .editorconfig has for it.</param>
    /// <returns>The convention, or null when the capitalization is missing or not known.</returns>
    public static NamingConvention Parse(string prefix, string suffix, string separator, string capitalization)
    {
        var mode = ReadCapitalization(capitalization);

        if(mode == 0)
            return null;

        return new NamingConvention(OrEmpty(prefix), OrEmpty(suffix), OrEmpty(separator), mode);
    }

    /// <summary>
    /// Whether a name is spelled as the convention wants.
    /// </summary>
    /// <param name="name">The name itself, without the "@" or the escapes the source may write it with.</param>
    /// <returns>True for a name of underscores and digits only as well, whatever the convention.</returns>
    public bool Accepts(ReadOnlySpan<char> name)
    {
        if(HasOnlyUnderscoresAndDigits(name))
            return true;

        if(!name.StartsWith(_prefix))
            return false;

        var rest = name.Slice(_prefix.Length);

        if(!rest.EndsWith(_suffix))
            return false;

        rest = rest.Slice(0, rest.Length - _suffix.Length);

        return !HasFieldPrefix(rest) && HasExpectedWords(rest);
    }

    private static int ReadCapitalization(string text)
    {
        if(string.CompareOrdinal(text, "pascal_case") == 0)
            return _pascalCase;

        if(string.CompareOrdinal(text, "camel_case") == 0)
            return _camelCase;

        if(string.CompareOrdinal(text, "first_word_upper") == 0)
            return _firstWordUpper;

        if(string.CompareOrdinal(text, "all_upper") == 0)
            return _allUpper;

        if(string.CompareOrdinal(text, "all_lower") == 0)
            return AllLower;

        return 0;
    }

    private static string OrEmpty(string text)
    {
        return text == null ? "" : text;
    }

    private static string Part(string name, string value)
    {
        return value.Length == 0 ? "" : ", " + name + " '" + value + "'";
    }

    private string CapitalizationName()
    {
        switch(_capitalization)
        {
            case _pascalCase:
                return "Pascal case";
            case _camelCase:
                return "camel case";
            case _firstWordUpper:
                return "only the first word capitalized";
            case _allUpper:
                return "all upper case";
            default:
                return "all lower case";
        }
    }

    private static bool HasOnlyUnderscoresAndDigits(ReadOnlySpan<char> name)
    {
        foreach(var character in name)
        {
            if(character != '_' && !char.IsDigit(character))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a name still starts with a prefix that is common for fields once the asked one is taken off: underscores, or
    /// "m_", "s_" or "t_" in either case, before a letter.
    /// </summary>
    private static bool HasFieldPrefix(ReadOnlySpan<char> name)
    {
        var length = 0;

        while(length < name.Length && name[length] == '_')
        {
            length++;
        }

        if(length == 0 && name.Length > 1 && name[1] == '_' && IsFieldLetter(name[0]))
            length = 2;

        return length > 0 && length < name.Length && char.IsLetter(name[length]);
    }

    private static bool IsFieldLetter(char character)
    {
        var lower = char.ToLowerInvariant(character);

        return lower == 'm' || lower == 's' || lower == 't';
    }

    private bool HasExpectedWords(ReadOnlySpan<char> text)
    {
        var rest = text;
        var isFirst = true;

        while(rest.Length > 0)
        {
            var end = _separator.Length == 0 ? -1 : rest.IndexOf(_separator);
            var word = end < 0 ? rest : rest.Slice(0, end);

            if(word.Length > 0)
            {
                if(!IsExpectedWord(word, isFirst))
                    return false;

                isFirst = false;
            }

            rest = end < 0 ? ReadOnlySpan<char>.Empty : rest.Slice(end + _separator.Length);
        }

        return true;
    }

    /// <summary>
    /// Only a letter of the wrong case fails a word: digits and letters without case suit every capitalization.
    /// </summary>
    private bool IsExpectedWord(ReadOnlySpan<char> word, bool isFirst)
    {
        switch(_capitalization)
        {
            case _pascalCase:
                return !char.IsLower(word[0]);
            case _camelCase:
                return isFirst ? !char.IsUpper(word[0]) : !char.IsLower(word[0]);
            case _firstWordUpper:
                return isFirst ? !char.IsLower(word[0]) : !char.IsUpper(word[0]);
            case _allUpper:
                return !HasLower(word);
            default:
                return !HasUpper(word);
        }
    }

    private static bool HasLower(ReadOnlySpan<char> word)
    {
        foreach(var character in word)
        {
            if(char.IsLower(character))
                return true;
        }

        return false;
    }

    private static bool HasUpper(ReadOnlySpan<char> word)
    {
        foreach(var character in word)
        {
            if(char.IsUpper(character))
                return true;
        }

        return false;
    }
}