using CF.Core.Code;

namespace CF.Analysis.Style;

/// <summary>
/// One name in a file that is not spelled as its naming rule wants.
/// </summary>
internal sealed class NamingMatch
{
    public NamingMatch(NamingRule rule, string name, SourceSpan span)
    {
        Rule = rule;
        Name = name;
        Span = span;
    }

    /// <summary>The rule the name was checked by, which is turned on.</summary>
    public NamingRule Rule { get; }

    /// <summary>The name itself, without the "@" or the escapes the source may write it with.</summary>
    public string Name { get; }

    /// <summary>The name as the source writes it: what the finding marks, and what a change has to touch.</summary>
    public SourceSpan Span { get; }
}