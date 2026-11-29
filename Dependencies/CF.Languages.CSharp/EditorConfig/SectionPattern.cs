using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The pattern of an .editorconfig section, such as *.cs or src/**.cs or *.{cs,vb}, and whether it matches a path
/// relative to the folder of the file (written with forward slashes). Case counts, as in the compiler.
/// </summary>
internal sealed class SectionPattern
{
    private readonly IReadOnlyList<Regex> _alternatives;

    public SectionPattern(string glob)
    {
        var expanded = ExpandBraces(glob);
        var alternatives = new List<Regex>(expanded.Count);

        foreach(var branch in expanded)
        {
            alternatives.Add(ToRegex(branch));
        }

        _alternatives = alternatives;
    }

    public bool Matches(string relativePath)
    {
        foreach(var alternative in _alternatives)
        {
            if(alternative.IsMatch(relativePath))
                return true;
        }

        return false;
    }

    private static List<string> ExpandBraces(string glob)
    {
        var group = FindGroup(glob);

        if(group == null)
            return new List<string> { glob };

        var bounds = new List<int>(group.Commas.Count + 2);

        bounds.Add(group.Open);
        bounds.AddRange(group.Commas);
        bounds.Add(group.Close);

        var span = glob.AsSpan();
        var prefix = span.Slice(0, group.Open);
        var suffix = span.Slice(group.Close + 1);
        var expanded = new List<string>();

        for(var i = 0; i < bounds.Count - 1; i++)
        {
            var item = span.Slice(bounds[i] + 1, bounds[i + 1] - bounds[i] - 1);

            expanded.AddRange(ExpandBraces(string.Concat(prefix, item, suffix)));
        }

        return expanded;
    }

    private static BraceGroup FindGroup(string glob)
    {
        for(var i = 0; i < glob.Length; i++)
        {
            if(glob[i] == '\\')
            {
                i++;
                continue;
            }

            var group = glob[i] == '{' ? ReadGroup(glob, i) : null;

            if(group != null)
                return group;
        }

        return null;
    }

    private static BraceGroup ReadGroup(string glob, int open)
    {
        var commas = new List<int>();
        var depth = 0;

        for(var index = open; index < glob.Length; index++)
        {
            var current = glob[index];

            if(current == '\\')
            {
                index++;
            }
            else if(current == '{')
            {
                depth++;
            }
            else if(current == ',' && depth == 1)
            {
                commas.Add(index);
            }
            else if(current == '}' && --depth == 0)
            {
                return commas.Count > 0 ? new BraceGroup(open, index, commas) : null;
            }
        }

        return null;
    }

    private static Regex ToRegex(string glob)
    {
        var text = glob.TrimStart('/');
        var builder = new StringBuilder(glob.Contains('/') ? "^" : "^(?:.*/)?");
        var index = 0;

        while(index < text.Length)
            index = AppendToken(builder, text, index) + 1;

        return new Regex(builder.Append('$').ToString(), RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Appends the regular expression of the token at the index and returns the index of the token's last character.
    /// </summary>
    private static int AppendToken(StringBuilder builder, string text, int index)
    {
        var current = text[index];
        var next = index + 1 < text.Length ? text[index + 1] : '\0';

        if(current == '\\' && next != '\0')
        {
            builder.Append(Regex.Escape(next.ToString()));
        }
        else if(current == '*' && next == '*')
        {
            builder.Append(".*");
        }
        else if(current == '*')
        {
            builder.Append("[^/]*");
        }
        else if(current == '?')
        {
            builder.Append("[^/]");
        }
        else if(current == '[' && FindClosingBracket(text, index + 1) > index + 1)
        {
            return AppendClass(builder, text, index);
        }
        else
        {
            builder.Append(Regex.Escape(current.ToString()));
        }

        return (current == '\\' && next != '\0') || (current == '*' && next == '*') ? index + 1 : index;
    }

    private static int FindClosingBracket(string text, int start)
    {
        var offset = text.AsSpan(start).IndexOf(']');

        return offset < 0 ? -1 : start + offset;
    }

    private static int AppendClass(StringBuilder builder, string text, int index)
    {
        var close = FindClosingBracket(text, index + 1);
        var content = text.AsSpan(index + 1, close - index - 1);
        var negated = content.StartsWith('!');
        var body = negated ? content.Slice(1) : content;
        var members = body.ToString().Replace("\\", "\\\\", StringComparison.Ordinal);

        builder.Append(negated ? "[^" : "[").Append(members).Append(']');

        return close;
    }
}