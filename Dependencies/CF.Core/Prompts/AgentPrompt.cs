using System;
using System.Collections.Generic;
using System.Text;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Core.Prompts;

/// <summary>
/// Writes what a review found as text that an AI coding agent can act on: the prompt for one finding, and the prompt for a
/// whole review. It only writes text: it reads no file, no clock and calls no model. Lines end with a line feed.
/// </summary>
public static class AgentPrompt
{
    private static int LinesAround { get; } = 2;
    private static string OpeningText { get; } = "CommitFence, the code review that runs before a push in this repository, found ";
    private static string Closing { get; } = "Change the code so that it follows the rule, and change nothing else. Do not silence the rule: no pragma, no allow comment, no change to .editorconfig or commitfence.json.";
    private static string Nothing { get; } = "CommitFence found nothing to fix.";
    private static string NothingButIncomplete { get; } = "CommitFence found nothing to fix, but it could not check everything.";

    /// <summary>
    /// The block of one finding: the rule, what it does to a push, where the finding is, what was found and the code around it.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="rule">What is known of its rule, or nothing.</param>
    /// <param name="source">The text of the finding's file as the reviewed tree held it, or nothing when it is not at hand.</param>
    /// <returns>The formatted block for the finding, with lines separated by line feeds.</returns>
    public static string Block(Finding finding, PromptRule rule, string source)
    {
        var lines = new List<string> { Heading(finding, rule) };

        if(rule != null && rule.Sentence != null)
            lines.Add("The rule: " + rule.Sentence);

        lines.Add(finding.Severity == Severity.Block ? "It blocks a push." : "It only warns.");
        if(finding.File != null)
            lines.Add(Where(finding));

        lines.Add("What was found: " + finding.Message);
        var code = Code(finding, source);

        return code.Count == 0 ? string.Join("\n", lines) : string.Join("\n", lines) + "\n\nThe code (the line is marked):\n" + string.Join("\n", code);
    }

    /// <summary>
    /// The prompt for one finding.
    /// </summary>
    /// <param name="finding">The finding to report.</param>
    /// <param name="rule">What is known of its rule, or <c>null</c>.</param>
    /// <param name="source">The text of the finding's file as the reviewed tree held it, or <c>null</c> when it is not at hand.</param>
    /// <returns>The prompt for the single finding, with lines separated by line feeds.</returns>
    public static string ForFinding(Finding finding, PromptRule rule, string source)
    {
        return OpeningText + "this. Fix it.\n\n" + Block(finding, rule, source) + "\n\n" + Closing;
    }

    /// <summary>
    /// The prompt for a whole review, the findings in the order given. Nothing found is one line, which says so when the review could not check everything.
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

    /// <summary>Writes the findings with the rule and source that each finding was judged with.</summary>
    /// <param name="request">The findings, how to find the source and the rule of each, and what the review could not check.</param>
    /// <returns>The prompt, with lines that end in a line feed.</returns>
    public static string ForReview(ReviewPromptRequest request)
    {
        var findings = request.Findings;
        var sourceOf = request.SourceOf;
        var ruleOf = request.RuleOf;
        var isIncomplete = request.IsIncomplete;
        var problems = CoverageProblems(request.Coverage);

        if(findings.Count == 0)
            return AddCoverage(new StringBuilder(isIncomplete || problems.Count > 0 ? NothingButIncomplete : Nothing), problems);

        var builder = new StringBuilder();

        builder.Append(Opening(findings)).Append("\n\n");
        for(var i = 0; i < findings.Count; i++)
        {
            var finding = findings[i];

            builder.Append($"{i + 1} of {findings.Count}\n").Append(Block(finding, ruleOf(finding), sourceOf(finding))).Append("\n\n");
        }

        return AddCoverage(builder.Append(Closing), problems);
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

    private static string AddCoverage(StringBuilder builder, List<Coverage> problems)
    {
        if(problems.Count > 0)
        {
            builder.Append("\n\nWhat could not be checked:\n");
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

    private static string Opening(IReadOnlyList<Finding> findings)
    {
        var files = CountDistinctFiles(findings);
        var things = findings.Count == 1 ? "1 thing" : $"{findings.Count} things";
        var inFiles = files == 1 ? "1 file" : $"{files} files";

        return $"{OpeningText}{things} in {inFiles}. Fix {(findings.Count == 1 ? "it" : "them")}.";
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
}