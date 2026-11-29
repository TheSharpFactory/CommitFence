using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>Lists the lines of the last commit that set a rule aside: the head line, the summary, then each file with its exemptions.</summary>
internal sealed class ExemptionsCommand
{
    private readonly IExemptionService _exemptions;
    private readonly CommandEnvironment _environment;

    public ExemptionsCommand(IExemptionService exemptions, CommandEnvironment environment)
    {
        _exemptions = exemptions;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        var rule = ReadRule(args, out var understood);

        if(!understood)
            return Fail(UsageText.Text);

        try
        {
            Show(_exemptions.Scan(_environment.CurrentFolder, false, CancellationToken.None), rule);
            return ExitCode.Passed;
        }
        catch(ExemptionScanException exception)
        {
            return Fail(exception.Message);
        }
    }

    /// <summary>The rule after --rule, or nothing; understood is false for anything but "exemptions list" with or without --rule.</summary>
    private static string ReadRule(string[] args, out bool understood)
    {
        understood = false;

        if(args.Length < 2 || args[1] != "list")
            return null;

        if(args.Length == 2)
        {
            understood = true;
            return null;
        }

        if(args.Length == 4 && args[2] == "--rule")
        {
            understood = true;
            return args[3];
        }

        return null;
    }

    private void Show(ExemptionScan scan, string rule)
    {
        var output = _environment.Output;

        if(scan.HasNoCommit)
        {
            output.WriteLine(ExemptionWords.NoCommitTitle);
            output.WriteLine(scan.NoCommitSentence);
            return;
        }

        output.WriteLine(scan.HeadLine);
        var shown = EntriesOf(scan, rule);

        if(shown.Count == 0)
        {
            ShowNone(rule);
            return;
        }

        var counts = new ExemptionCounts(shown);

        output.WriteLine();
        output.WriteLine(counts.WithoutReason == 0 ? counts.Summary : $"{counts.Summary}. {counts.WithoutReasonButton}");
        foreach(var file in counts.Files)
        {
            output.WriteLine();
            output.WriteLine(file.Path);
            foreach(var entry in file.Exemptions)
            {
                output.WriteLine("  " + Row(entry));
            }
        }
    }

    /// <summary>
    /// Every exemption of the scan, or only those of one rule; rule ids are compared apart from case, the way a rule
    /// is found by the id a person types.
    /// </summary>
    private static List<ExemptionEntry> EntriesOf(ExemptionScan scan, string rule)
    {
        var entries = new List<ExemptionEntry>();

        foreach(var entry in scan.Exemptions)
        {
            if(rule == null || string.Equals(entry.RuleId, rule, StringComparison.OrdinalIgnoreCase))
                entries.Add(entry);
        }

        return entries;
    }

    private void ShowNone(string rule)
    {
        var output = _environment.Output;

        output.WriteLine();
        output.WriteLine(rule == null ? ExemptionWords.EmptyTitle : $"No exemptions of {rule}");
        if(rule != null)
            return;

        output.WriteLine(ExemptionWords.EmptySentence);
        output.WriteLine("  " + ExemptionWords.EmptyExample);
    }

    /// <summary>"line 208  TEAM010  No reason given (a finding)": the line, the rule, the form of a pragma or an attribute, the reason.</summary>
    private static string Row(ExemptionEntry entry)
    {
        var parts = new List<string> { "line " + entry.Line.ToString(CultureInfo.InvariantCulture), entry.RuleId };
        var form = ExemptionWords.FormOf(entry.Form);

        if(form != null)
            parts.Add(form);

        parts.Add(entry.IsFinding ? ExemptionWords.NoReason + " (a finding)" : ExemptionWords.ReasonOf(entry));
        return string.Join("  ", parts);
    }

    private ExitCode Fail(string message)
    {
        _environment.Error.WriteLine(message);
        return ExitCode.BadSettingsOrUsage;
    }
}