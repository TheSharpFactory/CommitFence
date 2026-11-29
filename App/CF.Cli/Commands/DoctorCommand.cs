using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CF.Core.Review;
using CF.Core.Services;
using CF.Core.Setup;

namespace CF.Cli.Commands;

/// <summary>Prints the shared Doctor report in plain text.</summary>
internal sealed class DoctorCommand
{
    private readonly IDoctorService _doctor;
    private readonly TextWriter _output;

    public DoctorCommand(IDoctorService doctor, TextWriter output)
    {
        _doctor = doctor;
        _output = output;
    }

    public ExitCode Run(string folder)
    {
        var report = _doctor.Check(folder);

        _output.WriteLine(report.Heading);
        _output.WriteLine(report.Verdict);
        ShowChecks(report.Checks);
        ShowMachine(report.Machine);
        _output.WriteLine();
        _output.WriteLine(FormattableString.Invariant($"Checked {report.CheckedAt:yyyy-MM-dd HH:mm:ss zzz}, in {report.Duration.TotalSeconds:0.0} s"));

        return report.Ready ? ExitCode.Passed : ExitCode.Blocked;
    }

    private void ShowChecks(IReadOnlyList<DoctorCheckResult> checks)
    {
        var group = (string)null;

        foreach(var check in checks)
        {
            if(group != check.Group)
            {
                group = check.Group;
                _output.WriteLine();
                _output.WriteLine(group);
            }

            _output.WriteLine($"{Mark(check.Outcome)} {check.Title}");
            _output.WriteLine($"  {check.Found}");
            if(check.Fix != null)
                ShowFix(check.Fix);
        }
    }

    private void ShowFix(DoctorFix fix)
    {
        _output.WriteLine($"  Fix: {fix.Text}");
        if(fix.Excerpt != null)
        {
            _output.WriteLine($"  {fix.Excerpt.Path}");
            if(fix.AfterMove != null || fix.Addition != null)
                _output.WriteLine($"  {DoctorFix.NowHeading}");

            ShowExcerpt(fix.Excerpt);
        }

        if(fix.AfterMove != null)
        {
            _output.WriteLine($"  {DoctorFix.AfterMoveHeading}");
            ShowExcerpt(fix.AfterMove);
        }

        if(fix.Addition != null)
        {
            _output.WriteLine($"  {DoctorFix.AfterAddingHeading}");
            ShowExcerpt(fix.Addition.After);
        }

        foreach(var action in fix.Actions)
        {
            if(action.Kind != DoctorActionKind.OpenFile && action.Kind != DoctorActionKind.OpenFolder)
                _output.WriteLine($"  {action.Label}: {action.Value}");
        }

        if(fix.EntryHint != null)
            _output.WriteLine($"  {fix.EntryHint}");
    }

    private void ShowExcerpt(DoctorExcerpt excerpt)
    {
        foreach(var line in excerpt.Lines)
        {
            var mark = excerpt.Marks(line.Number) ? '>' : ' ';

            _output.WriteLine($"  {mark} {line.Number.ToString(CultureInfo.InvariantCulture)} | {line.Text}");
        }
    }

    private void ShowMachine(DoctorMachineFacts machine)
    {
        _output.WriteLine();
        _output.WriteLine("This machine");
        _output.WriteLine($"  Program   {machine.ProgramPath}");
        _output.WriteLine($"  Version   {machine.ProgramVersion}");
        _output.WriteLine($"  Git       {TextOr(machine.GitVersion, "Not found")}");
        _output.WriteLine($"  .NET SDK  {TextOr(machine.SdkVersion, "Unknown")}");
        _output.WriteLine($"  Data      {TextOr(machine.DataFolder, "Unknown")}");
    }

    private static string TextOr(string text, string fallback)
    {
        if(text == null)
            return fallback;

        return text;
    }

    private static string Mark(DoctorOutcome outcome)
    {
        switch(outcome)
        {
            case DoctorOutcome.Passes:
                return "[Pass]";
            case DoctorOutcome.Fails:
                return "[Fail]";
            case DoctorOutcome.NotChecked:
                return "[Not checked]";
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome));
        }
    }
}