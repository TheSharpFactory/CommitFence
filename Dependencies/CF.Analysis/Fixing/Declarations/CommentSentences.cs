using System.Collections.Generic;
using System.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The sentences a person gets when a fix writes documentation: what was written, and that the words are theirs to write.
/// </summary>
internal static class CommentSentences
{
    /// <summary>The sentence for a whole comment written where there was none.</summary>
    public static string WholeComment()
    {
        return "This writes a documentation comment with an empty summary. Write it before you commit.";
    }

    /// <summary>The sentence for the elements added to a comment that was there, each named.</summary>
    /// <param name="gap">What was added.</param>
    public static string Adds(CommentGap gap)
    {
        var items = new List<string>();

        if(gap.NeedsSummary)
            items.Add(RunReasons.Quoted("summary"));

        if(gap.TypeParams.Count > 0)
            items.Add(RunReasons.Quoted("typeparam") + " for " + Joined(Quoted(gap.TypeParams)));

        if(gap.Params.Count > 0)
            items.Add(RunReasons.Quoted("param") + " for " + Joined(Quoted(gap.Params)));

        if(gap.Returns.Count > 0)
            items.Add(RunReasons.Quoted("returns"));

        var pronoun = gap.Count == 1 ? "it" : "them";

        return "This adds " + Joined(items) + " to the documentation, with no words. Write " + pronoun + " before you commit.";
    }

    private static List<string> Quoted(List<CommentPart> parts)
    {
        var names = new List<string>();

        foreach(var part in parts)
        {
            names.Add(RunReasons.Quoted(part.Name));
        }

        return names;
    }

    // One item as it is, two with an and, more with commas and an and before the last.
    private static string Joined(List<string> items)
    {
        var text = new StringBuilder();

        for(var i = 0; i < items.Count; i++)
        {
            if(i > 0)
                text.Append(i == items.Count - 1 ? " and " : ", ");

            text.Append(items[i]);
        }

        return text.ToString();
    }
}