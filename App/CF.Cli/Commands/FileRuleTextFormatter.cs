using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Writes the rules a repository's own file sets as plain text for the terminal: a heading and a line for each rule in
/// a list, a few lines for one rule.
/// </summary>
internal static class FileRuleTextFormatter
{
    private static string NotUnderstood { get; } = "not understood";

    public static IReadOnlyList<string> FormatListing(FileRuleListing listing)
    {
        var lines = new List<string>();

        if(listing.File != null)
            lines.Add(FormatHeading(listing));

        var idWidth = WidestId(listing);

        foreach(var rule in listing.Rules)
        {
            lines.Add(FormatListLine(rule, idWidth));
            if(rule.Note != null)
                lines.Add(new string(' ', idWidth + 2) + rule.Note);

            foreach(var line in rule.ExceptionLines())
            {
                lines.Add(new string(' ', idWidth + 2) + char.ToLowerInvariant(line[0]) + line.AsSpan(1).ToString());
            }
        }

        lines.AddRange(listing.Notes);

        return lines;
    }

    private static int WidestId(FileRuleListing listing)
    {
        var widest = 0;

        foreach(var rule in listing.Rules)
        {
            widest = Math.Max(widest, rule.Id.Length);
        }

        return widest;
    }

    public static string FormatDetail(FileRule rule)
    {
        var builder = new StringBuilder();

        builder.AppendLine(rule.Title == null ? rule.Id : $"{rule.Id}  {rule.Title}");
        if(rule.Main != null)
            AppendLine(builder, "setting", $"'{rule.Setting}'");
        if(rule.Severity.HasValue)
            AppendLine(builder, "severity", FormatSeverity(rule.Severity.Value));

        AppendLine(builder, "status", FormatStatus(rule));
        if(rule.Note != null)
            AppendLine(builder, "note", rule.Note);
        AppendLine(builder, "file", !rule.Line.HasValue ? rule.File : $"{rule.File}, line {rule.Line}");
        AppendLine(builder, "source", $"set in {rule.File}; the product does not change that file");

        if(rule.Exceptions.Count > 0)
        {
            var places = new List<FileRulePlace>(rule.Places);
            var count = places.Count;
            var scope = rule.Main == null ? ", for some files only" : string.Empty;
            var order = count > 1 ? "; a later line overrides an earlier one" : string.Empty;

            AppendLine(builder, "lines", $"{count} {(count == 1 ? "line sets" : "lines set")} this rule{scope}{order}");
            foreach(var place in places)
            {
                builder.AppendLine($"            {place.Effect.ToLowerInvariant()} for {rule.Scope(place)}, line {place.Line} ('{place.Setting}')");
            }
        }

        return builder.ToString().TrimEnd();
    }

    private static string FormatHeading(FileRuleListing listing)
    {
        return listing.Rules.Count == 0 ? $"{listing.File}: no rules set" : $"{listing.File}: {listing.Rules.Count} {StrictnessReport.RuleWord(listing.Rules.Count)}";
    }

    private static string FormatListLine(FileRule rule, int idWidth)
    {
        var title = rule.Title == null ? string.Empty : rule.Title + "  ";
        var setting = rule.State == FileRuleState.NotUnderstood ? $"setting '{rule.Setting}', " : string.Empty;

        var location = !rule.Line.HasValue ? string.Empty : $"line {rule.Line}";

        return $"{rule.Id.PadRight(idWidth)}  {FormatState(rule),-14}  {FormatEffect(rule),-6}  {title}{setting}{location}".TrimEnd();
    }

    private static string FormatState(FileRule rule)
    {
        if(rule.Main == null)
            return "not set";

        switch(rule.State)
        {
            case FileRuleState.On:
                return "on";
            case FileRuleState.Off:
                return "off";
            case FileRuleState.OwnDefault:
                return "default";
            default:
                return NotUnderstood;
        }
    }

    private static string FormatEffect(FileRule rule)
    {
        if(!rule.Severity.HasValue)
            return string.Empty;

        return rule.Severity == Severity.Block ? "blocks" : "warns";
    }

    private static string FormatSeverity(Severity severity)
    {
        return severity == Severity.Block ? "block" : "warn";
    }

    private static string FormatStatus(FileRule rule)
    {
        if(rule.Exceptions.Count > 0)
            return $"{FormatMainForAllFiles(rule)} for all {rule.Language} files; {FormatOtherLines(rule)} for some files";

        switch(rule.State)
        {
            case FileRuleState.On:
                return "on";
            case FileRuleState.Off:
                return rule.Main != null && rule.Main.IsOffByStrictness ? "off under the current strictness" : "off";
            case FileRuleState.OwnDefault:
                return "the rule's own default applies, which is not known here";
            default:
                return "not a severity word, so it has no effect the product can state";
        }
    }

    private static string FormatMainForAllFiles(FileRule rule)
    {
        if(rule.Main == null)
            return "not set";

        switch(rule.State)
        {
            case FileRuleState.On:
                return FormatEffect(rule);
            case FileRuleState.Off:
                return rule.Main.IsOffByStrictness ? "off under the current strictness" : "off";
            case FileRuleState.OwnDefault:
                return "the rule's own default";
            default:
                return NotUnderstood;
        }
    }

    private static string FormatOtherLines(FileRule rule)
    {
        var count = rule.Exceptions.Count.ToString(CultureInfo.InvariantCulture);
        var other = rule.Main == null ? string.Empty : "other ";
        var verb = rule.Exceptions.Count == 1 ? "line sets" : "lines set";

        return $"{count} {other}{verb} it";
    }

    private static void AppendLine(StringBuilder builder, string label, string text)
    {
        builder.AppendLine($"  {label + ":",-9} {text}");
    }
}