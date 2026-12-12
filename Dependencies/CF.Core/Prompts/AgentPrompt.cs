using System;
using System.Collections.Generic;
using System.Text;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Core.Prompts;

/// <summary>
/// Writes what a review found as text that an AI coding agent can act on: the prompt for one finding, and the prompt for a
/// whole review. It only writes text: it reads no file, no clock and calls no model. Lines end with a line feed. A review
/// of the unstaged changes is named as such; every other scope keeps the wording of a review before a push.
/// </summary>
public static class AgentPrompt
{
    private static int LinesAround { get; } = 2;
    private static string Closing { get; } = "Change the code so that it follows the rule, and change nothing else. Do not silence the rule: no pragma, no allow comment, no change to .editorconfig or commitfence.json.";

    private static PromptWording PushWording { get; } = new PromptWording
    {
        Opening = "CommitFence, the code review that runs before a push in this repository, found ",
        Blocks = "It blocks a push.",
        Warns = "It only warns.",
        CodeHeading = "The code (the line is marked):",
        Nothing = "CommitFence found nothing to fix.",
        NothingButIncomplete = "CommitFence found nothing to fix, but it could not check everything.",
        IncompleteNote = null,
        CoverageHeading = "What could not be checked:",
        Closing = Closing
    };

    private static PromptWording UnstagedWording { get; } = new PromptWording
    {
        Opening = "CommitFence, reviewing the unstaged changes in this repository's working folder, found ",
        Blocks = "It blocks: the review of the unstaged changes fails until it is fixed.",
        Warns = "It only warns: on its own it does not make the review of the unstaged changes fail.",
        CodeHeading = "Working-copy excerpt captured during review (the line is marked):",
        Nothing = "CommitFence found nothing to fix in the unstaged changes.",
        NothingButIncomplete = "CommitFence found nothing to fix in the unstaged changes, but it could not check everything.",
        IncompleteNote = "CommitFence could not check all of the unstaged changes.",
        CoverageHeading = "What in the unstaged changes could not be checked:",
        Closing = Closing + " Then review the unstaged changes again before you stage them."
    };

    /// <summary>
    /// The block of one finding, worded for a review before a push: the rule, what it does to a push, where the finding is,
    /// what was found and the code around it.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="rule">What is known of its rule, or nothing.</param>
    /// <param name="source">The text of the finding's file as the reviewed tree held it, or nothing when it is not at hand.</param>
    /// <returns>The formatted block for the finding, with lines separated by line feeds.</returns>
    public static string Block(Finding finding, PromptRule rule, string source)
    {
        return Block(finding, rule, source, PushWording);
    }

    /// <summary>
    /// The block of one finding, worded for what the review looked at: the rule, whether it blocks or only warns, where the
    /// finding is, what was found and the code around it.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="rule">What is known of its rule, or nothing.</param>
    /// <param name="source">The text of the finding's file as the review read it, or nothing when it is not at hand.</param>
    /// <param name="scope">What the review was asked to look at.</param>
    /// <returns>The formatted block for the finding, with lines separated by line feeds.</returns>
    public static string Block(Finding finding, PromptRule rule, string source, ScopeKind scope)
    {
        return Block(finding, rule, source, WordingOf(scope));
    }

    /// <summary>
    /// The prompt for one finding, worded for a review before a push.
    /// </summary>
    /// <param name="finding">The finding to report.</param>
    /// <param name="rule">What is known of its rule, or <c>null</c>.</param>
    /// <param name="source">The text of the finding's file as the reviewed tree held it, or <c>null</c> when it is not at hand.</param>
    /// <returns>The prompt for the single finding, with lines separated by line feeds.</returns>
    public static string ForFinding(Finding finding, PromptRule rule, string source)
    {
        return ForFinding(finding, rule, source, PushWording);
    }

    /// <summary>
    /// The prompt for one finding, worded for what the review looked at.
    /// </summary>
    /// <param name="finding">The finding to report.</param>
    /// <param name="rule">What is known of its rule, or <c>null</c>.</param>
    /// <param name="source">The text of the finding's file as the review read it, or <c>null</c> when it is not at hand.</param>
    /// <param name="scope">What the review was asked to look at.</param>
    /// <returns>The prompt for the single finding, with lines separated by line feeds.</returns>
    public static string ForFinding(Finding finding, PromptRule rule, string source, ScopeKind scope)
    {
        return ForFinding(finding, rule, source, WordingOf(scope));
    }

    /// <summary>
    /// The prompt for a whole review before a push, the findings in the order given. Nothing found is one line, which says
    /// so when the review could not check everything.
    /// </summary>
    /// <param name="findings">The findings.</param>
    /// <param name="sources">The text of the files that have findings, by the path a finding names.</param>
    /// <param name="rules">What is known of the rules, by rule id.</param>
    /// <param name="isIncomplete">Whether the review could not check everything.</param>
    /// <returns>The prompt, with lines that end in a line feed.</returns>
    public static string ForReview(IReadOnlyList<Finding> findings, IReadOnlyDictionary<string, string> sources, IReadOnlyDictionary<string, PromptRule> rules, bool isIncomplete)
    {
        var lookup = new DictionaryPromptLookup(sources, rules);

        return ForReview(new ReviewPromptRequest
        {
            Findings = findings,
            SourceOf = lookup.SourceOf,
            RuleOf = lookup.RuleOf,
            IsIncomplete = isIncomplete
        });
    }

    /// <summary>Writes the findings with the rule and source that each finding was judged with, worded for the request's scope.</summary>
    /// <param name="request">The findings, how to find the source and the rule of each, what the review could not check and what it looked at.</param>
    /// <returns>The prompt, with lines that end in a line feed.</returns>
    public static string ForReview(ReviewPromptRequest request)
    {
        var wording = WordingOf(request.Scope);
        var findings = request.Findings;
        var sourceOf = request.SourceOf;
        var ruleOf = request.RuleOf;
        var isIncomplete = request.IsIncomplete;
        var problems = CoverageProblems(request.Coverage);

        if(findings.Count == 0)
            return AddCoverage(new StringBuilder(isIncomplete || problems.Count > 0 ? wording.NothingButIncomplete : wording.Nothing), problems, wording);

        var builder = new StringBuilder();

        builder.Append(Opening(findings, wording)).Append("\n\n");
        for(var i = 0; i < findings.Count; i++)
        {
            var finding = findings[i];

            builder.Append($"{i + 1} of {findings.Count}\n").Append(Block(finding, ruleOf(finding), sourceOf(finding), wording)).Append("\n\n");
        }

        builder.Append(wording.Closing);
        if(isIncomplete && problems.Count == 0 && wording.IncompleteNote != null)
            builder.Append("\n\n").Append(wording.IncompleteNote);

        return AddCoverage(builder, problems, wording);
    }

    private static PromptWording WordingOf(ScopeKind scope)
    {
        return scope == ScopeKind.Unstaged ? UnstagedWording : PushWording;
    }

    private static string ForFinding(Finding finding, PromptRule rule, string source, PromptWording wording)
    {
        return wording.Opening + "this. Fix it.\n\n" + Block(finding, rule, source, wording) + "\n\n" + wording.Closing;
    }

    private static string Block(Finding finding, PromptRule rule, string source, PromptWording wording)
    {
        var lines = new List<string> { Heading(finding, rule) };

        if(rule != null && rule.Sentence != null)
            lines.Add("The rule: " + rule.Sentence);

        lines.Add(finding.Severity == Severity.Block ? wording.Blocks : wording.Warns);
        if(finding.File != null)
            lines.Add(Where(finding));

        lines.Add("What was found: " + finding.Message);
        var code = Code(finding, source);

        return code.Count == 0 ? string.Join("\n", lines) : string.Join("\n", lines) + "\n\n" + wording.CodeHeading + "\n" + string.Join("\n", code);
    }

    private static List<Coverage> CoverageProblems(IReadOnlyList<Coverage> coverage)
    {
        var problems = new List<Coverage>();

        if(coverage == null)
            return problems;

        foreach(var entry in coverage)
        {
            if(entry.Status != CoverageStatus.Reviewed)
                problems.Add(entry);
        }

        return problems;
    }

    private static string AddCoverage(StringBuilder builder, List<Coverage> problems, PromptWording wording)
    {
        if(problems.Count > 0)
        {
            builder.Append("\n\n").Append(wording.CoverageHeading).Append('\n');
            for(var i = 0; i < problems.Count; i++)
            {
                if(i > 0)
                    builder.Append('\n');

                var entry = problems[i];

                builder.Append($"- {entry.What}: {entry.Reason}");
            }
        }

        return builder.ToString();
    }

    private static string Opening(IReadOnlyList<Finding> findings, PromptWording wording)
    {
        var files = CountDistinctFiles(findings);
        var things = findings.Count == 1 ? "1 thing" : $"{findings.Count} things";
        var inFiles = files == 1 ? "1 file" : $"{files} files";

        return $"{wording.Opening}{things} in {inFiles}. Fix {(findings.Count == 1 ? "it" : "them")}.";
    }

    private static int CountDistinctFiles(IReadOnlyList<Finding> findings)
    {
        var files = new HashSet<string>(StringComparer.Ordinal);

        foreach(var finding in findings)
        {
            if(finding.File != null)
                files.Add(finding.File);
        }

        return files.Count;
    }

    private static string Heading(Finding finding, PromptRule rule)
    {
        if(rule == null || string.IsNullOrEmpty(rule.Title))
            return finding.RuleId;

        return $"{finding.RuleId}: {rule.Title}";
    }

    private static string Where(Finding finding)
    {
        var path = finding.File.Replace('\\', '/');

        return !finding.Line.HasValue ? $"Where: {path}" : $"Where: {path}, line {finding.Line.Value}";
    }

    private static List<string> Code(Finding finding, string source)
    {
        if(source == null || finding.File == null || !finding.Line.HasValue)
            return new List<string>();

        var lines = Excerpt.Around(source, finding.Line.Value, LinesAround);

        if(lines.Count == 0)
            return new List<string>();

        var width = lines[lines.Count - 1].Number.ToString().Length;
        var formatted = new List<string>(lines.Count);

        foreach(var line in lines)
        {
            formatted.Add(FormatLine(line, source, width, line.Number == finding.Line.Value));
        }

        return formatted;
    }

    private static string FormatLine(ExcerptLine line, string source, int width, bool isMarked)
    {
        var marker = isMarked ? ">" : " ";

        return $"{marker}   {line.Number.ToString().PadLeft(width)} | {source.AsSpan(line.Start, line.End - line.Start)}";
    }

    /// <summary>
    /// The sentences that change with what a review looked at.
    /// </summary>
    private sealed class PromptWording
    {
        public string Opening { get; init; }

        public string Blocks { get; init; }

        public string Warns { get; init; }

        public string CodeHeading { get; init; }

        public string Nothing { get; init; }

        public string NothingButIncomplete { get; init; }

        public string IncompleteNote { get; init; }

        public string CoverageHeading { get; init; }

        public string Closing { get; init; }
    }
}