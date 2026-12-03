using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// What an existing documentation comment lacks to be complete, in the model's own lines: the summary, a typeparam for each type
/// parameter that has none, a param for each parameter that has none, and a returns.
/// </summary>
internal sealed class CommentGap
{
    private CommentGap()
    {
    }

    /// <summary>True when the comment has no summary.</summary>
    public bool NeedsSummary { get; private set; }

    /// <summary>The lines of the summary the comment lacks; none when it has one.</summary>
    public List<string> SummaryLines { get; } = new List<string>();

    /// <summary>The typeparam elements the comment lacks.</summary>
    public List<CommentPart> TypeParams { get; } = new List<CommentPart>();

    /// <summary>The param elements the comment lacks.</summary>
    public List<CommentPart> Params { get; } = new List<CommentPart>();

    /// <summary>The lines of the returns element the comment lacks; none when it has one or none is asked for.</summary>
    public List<string> Returns { get; } = new List<string>();

    /// <summary>True when nothing is lacking.</summary>
    public bool IsEmpty
    {
        get
        {
            return !NeedsSummary && TypeParams.Count == 0 && Params.Count == 0 && Returns.Count == 0;
        }
    }

    /// <summary>How many elements the comment lacks.</summary>
    public int Count
    {
        get
        {
            return (NeedsSummary ? 1 : 0) + TypeParams.Count + Params.Count + (Returns.Count > 0 ? 1 : 0);
        }
    }

    /// <summary>What the comment the model writes has that the comment of the code has not.</summary>
    /// <param name="parts">The comment the model writes for the declaration.</param>
    /// <param name="elements">The elements the comment of the code has.</param>
    public static CommentGap Between(CommentParts parts, CommentElements elements)
    {
        var gap = new CommentGap();

        if(!elements.HasSummary)
        {
            gap.NeedsSummary = true;
            gap.SummaryLines.AddRange(parts.Top);
        }

        foreach(var part in parts.TypeParams)
        {
            if(part.Name.Length > 0 && !elements.HasTypeParam(part.Name))
                gap.TypeParams.Add(part);
        }

        foreach(var part in parts.Params)
        {
            if(part.Name.Length > 0 && !elements.HasParam(part.Name))
                gap.Params.Add(part);
        }

        if(!elements.HasReturns)
            gap.Returns.AddRange(parts.Returns);

        return gap;
    }

    /// <summary>The lines of the typeparam elements and then of the param elements: what goes before a returns element.</summary>
    public List<string> MiddleLines()
    {
        var lines = new List<string>();

        AddLinesOf(lines, TypeParams);
        AddLinesOf(lines, Params);

        return lines;
    }

    /// <summary>Every line the comment lacks, in the order of the comment the model writes.</summary>
    public List<string> AllLines()
    {
        var lines = new List<string>(SummaryLines);

        lines.AddRange(MiddleLines());
        lines.AddRange(Returns);

        return lines;
    }

    private static void AddLinesOf(List<string> lines, List<CommentPart> parts)
    {
        foreach(var part in parts)
        {
            lines.AddRange(part.Lines);
        }
    }
}