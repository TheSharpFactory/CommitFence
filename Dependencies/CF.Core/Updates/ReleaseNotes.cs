using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CF.Core.Updates;

/// <summary>
/// The release text (Markdown) as plain text for the notice the program shows before it updates.
/// </summary>
public static partial class ReleaseNotes
{
    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex LinkPattern();

    /// <summary>
    /// The release text as plain text: what comes before its Downloads section. The lines a paragraph or a list item
    /// was wrapped over are joined again, list items start with a bullet, headings stand on their own line, and
    /// Markdown marks, links and tables are left out. Cut after the block that passes <paramref name="maxLength" />
    /// characters. Null when there is no text.
    /// </summary>
    /// <param name="markdown">The release text, written in Markdown.</param>
    /// <param name="maxLength">The length after which the text is cut at the end of the block that passes it.</param>
    /// <returns>The plain text, or null when there is none.</returns>
    public static string Summarize(string markdown, int maxLength)
    {
        if(string.IsNullOrWhiteSpace(markdown))
            return null;

        var blocks = ReadBlocks(markdown);
        var text = new StringBuilder();

        for(var i = 0; i < blocks.Count; i++)
        {
            if(i > 0 && text.Length + blocks[i].Text.Length > maxLength)
            {
                text.Append("\n…");
                break;
            }

            if(i > 0)
                text.Append(IsTight(blocks[i - 1], blocks[i]) ? "\n" : "\n\n");

            text.Append(blocks[i].Text);
        }

        var result = text.ToString().Trim();

        return result.Length == 0 ? null : result;
    }

    /// <summary>
    /// The same text as <see cref="Summarize" />, line by line, for a view to lay out: headings, list items (without
    /// their bullet) and paragraphs, cut the same way with a last "…" line.
    /// </summary>
    /// <param name="markdown">The release text, written in Markdown.</param>
    /// <param name="maxLength">The length after which the text is cut at the end of the block that passes it.</param>
    /// <returns>The lines of the text, with a last "…" line when it was cut; none when there is no text.</returns>
    public static List<ReleaseNoteLine> Lines(string markdown, int maxLength)
    {
        var result = new List<ReleaseNoteLine>();

        if(string.IsNullOrWhiteSpace(markdown))
            return result;

        var blocks = ReadBlocks(markdown);
        var length = 0;

        for(var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];

            if(i > 0 && length + block.Text.Length > maxLength)
            {
                result.Add(new ReleaseNoteLine { Text = "…" });
                break;
            }

            length += block.Text.Length;
            var text = block.IsListItem ? block.Text.AsSpan(2).ToString() : block.Text;

            result.Add(new ReleaseNoteLine { Text = text, Marked = block.Marked, IsHeading = block.IsHeading, IsListItem = block.IsListItem });
        }

        return result;
    }

    /// <summary>
    /// A heading sits right on what it heads, and list items on each other; everything else has a blank line between.
    /// </summary>
    private static bool IsTight(NotesBlock previous, NotesBlock next)
    {
        return previous.IsHeading || (previous.IsListItem && next.IsListItem);
    }

    private static List<NotesBlock> ReadBlocks(string markdown)
    {
        var blocks = new List<NotesBlock>();
        var current = (NotesBlock)null;
        var remaining = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var rawLine = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            var line = rawLine.Trim();

            if(line.StartsWith('#'))
            {
                var heading = CleanInline(line.TrimStart('#').ToString());

                // the heading is written by a person, in any letter case
                if(string.Equals(heading, "Downloads", StringComparison.OrdinalIgnoreCase))
                    break;

                current = null;
                if(heading.Length > 0)
                    blocks.Add(new NotesBlock { Text = heading, Marked = heading, IsHeading = true });

                continue;
            }

            if(line.Length == 0 || line.StartsWith('|') || line.SequenceEqual("---"))
            {
                current = null;
                continue;
            }

            if(line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                var itemText = line.Slice(2).ToString();

                current = new NotesBlock { Text = "• " + CleanInline(itemText), Marked = KeepMarks(itemText), IsListItem = true };
                blocks.Add(current);
                continue;
            }

            var lineText = line.ToString();

            // a wrapped line: it continues the paragraph or list item above it
            if(current != null)
            {
                current.Text += " " + CleanInline(lineText);
                current.Marked += " " + KeepMarks(lineText);
                continue;
            }

            current = new NotesBlock { Text = CleanInline(lineText), Marked = KeepMarks(lineText) };
            blocks.Add(current);
        }

        return blocks;
    }

    /// <summary>
    /// Bold and code marks out, a link as its text.
    /// </summary>
    private static string CleanInline(string text)
    {
        var plain = text.Replace("**", string.Empty, StringComparison.Ordinal).Replace("`", string.Empty, StringComparison.Ordinal);

        return LinkPattern().Replace(plain, "$1").Trim();
    }

    /// <summary>
    /// A link as its text; the bold and code marks stay, for a view that draws them.
    /// </summary>
    private static string KeepMarks(string text)
    {
        return LinkPattern().Replace(text, "$1").Trim();
    }
}